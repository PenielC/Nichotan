# Deploying Nichotan to Azure

How the pieces fit is in [ADR 0002](adr/0002-azure-deployment.md). This is the step-by-step.

You need: an Azure subscription where you are **Owner**, the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) (`az`), and admin rights on the GitHub repository.

## One-time setup

### 1. Choose names and a region

```bash
az login
az account set --subscription "<subscription id or name>"
LOCATION=southafricanorth        # confirm the services in the ADR are available there; otherwise e.g. westeurope
RG=nichotan-prod
```

### 2. Enable the Azure services used

```bash
for p in Microsoft.App Microsoft.ContainerRegistry Microsoft.DBforPostgreSQL Microsoft.Communication \
         Microsoft.Storage Microsoft.OperationalInsights Microsoft.ManagedIdentity Microsoft.CognitiveServices; do az provider register --namespace $p; done
```

### 3. Create the resource group

```bash
az group create --name $RG --location $LOCATION
```

### 4. Let GitHub deploy without a stored password (OIDC)

```bash
APP_ID=$(az ad app create --display-name nichotan-github-deploy --query appId -o tsv)
az ad sp create --id $APP_ID
SUB_ID=$(az account show --query id -o tsv)
# Owner on this one resource group only: the deployment creates role assignments (image pull, storage access), which Contributor cannot.
az role assignment create --assignee $APP_ID --role Owner --scope /subscriptions/$SUB_ID/resourceGroups/$RG
# Trust runs of the "production" environment in this repository
az ad app federated-credential create --id $APP_ID --parameters '{
  "name": "github-production",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:PenielC/Nichotan:environment:production",
  "audiences": ["api://AzureADTokenExchange"]
}'
echo "client id: $APP_ID   tenant: $(az account show --query tenantId -o tsv)   subscription: $SUB_ID"
```

### 5. Configure GitHub

Repository → Settings → **Environments** → create `production` (optionally add yourself as a required reviewer so each deployment waits for approval).

Under that environment (or repository) add:

| Kind | Name | Value |
| --- | --- | --- |
| Variable | `AZURE_CLIENT_ID` | the `client id` printed above |
| Variable | `AZURE_TENANT_ID` | the tenant id |
| Variable | `AZURE_SUBSCRIPTION_ID` | the subscription id |
| Variable | `AZURE_RESOURCE_GROUP` | `nichotan-prod` |
| Variable | `BOOTSTRAP_ADMIN_EMAIL` | the first administrator's email |
| Variable | `NOTIFY_EMAIL` | mailbox told about enquiries and applications (default `enquiries@nichotan.com`) |
| Variable | `EMAIL_DATA_LOCATION` | where email data is kept: `Africa`, `Europe`, `UK`, `United States`… (default `Europe`) |
| Variable | `WEB_BASE_URL` | normally leave empty (the address is taken from `CUSTOM_DOMAIN`) |
| Variable | `CUSTOM_DOMAIN`, `CUSTOM_DOMAIN_CERT_ID` | added later: see "Using Nichotan's own domain" |
| Variables | `SMTP_HOST`, `SMTP_PORT`, `SMTP_USERNAME`, `SMTP_FROM_ADDRESS`, `SMTP_REPLY_TO`, `SMTP_INFO_FROM_ADDRESS`, `SMTP_INFO_USERNAME` | optional: send email through your own mailboxes instead of Azure Communication Services. See "Sending from your own mailboxes" |
| Secret | `SMTP_PASSWORD`, `SMTP_INFO_PASSWORD` | the mailbox passwords for the above |
| Variables | `EMAIL_INFO_FROM_ADDRESS`, `EMAIL_REPLY_TO` | optional, Azure Communication Services only: a second sender on the verified domain, and where replies go |
| Secret | `POSTGRES_ADMIN_PASSWORD` | a long random password (`openssl rand -base64 32`) |
| Secret | `JWT_SECRET` | a different long random value (at least 32 characters) |
| Secret | `BOOTSTRAP_ADMIN_PASSWORD` | the first administrator's temporary password (see "After the first deployment") |

Keep `POSTGRES_ADMIN_PASSWORD` and `JWT_SECRET` stable: changing `JWT_SECRET` signs everyone out.

## Deploying

Push to `main` (or Actions → *Build, test and deploy to Azure* → Run workflow). The pipeline:

1. runs the backend tests, frontend checks and a compile of the Bicep file (on every pull request too);
2. provisions the registry, database, storage and email (first run takes about 10–15 minutes);
3. builds both images, tags them with the commit, and pushes them;
4. creates/updates the two apps, then checks the site answers through the web app to the API.

The site address is printed by the last step (`https://nichotan-web.<random>.<region>.azurecontainerapps.io`).

**Rollback:** Actions → Run workflow → give an earlier commit SHA in `rollback_tag`. Images are kept in the registry, so nothing is rebuilt. Database migrations are not undone: a release that changed the schema needs a forward fix instead.

## After the first deployment

1. Open the site and sign in as the bootstrap administrator. Staff must set up an authenticator app (MFA) at first sign-in.
2. **Delete the `BOOTSTRAP_ADMIN_PASSWORD` secret** in GitHub and run the workflow again, so the temporary password is no longer stored. Change the password first if you wish.
3. In the Messages page, check that a test email is sent (register a test student, or trigger a password reset). The sender is `DoNotReply@<generated>.azurecomm.net` until you attach your own domain.

## Using Nichotan's own domain

**Website** (for example `app.nichotan.com`). The domain has to be recorded in the deployment as well as in the portal, otherwise the next deployment removes it.

1. Push the version of `infra/main.bicep` and the workflow that know about `customDomain` (they do from 2026-11-19) and let it deploy once.
2. Find the two values DNS needs:
   ```powershell
   az containerapp env show -g nichotan-prod -n nichotan-env --query "{ip:properties.staticIp, verificationId:properties.customDomainConfiguration.customDomainVerificationId}" -o json
   ```
3. At the domain provider create: an **A** record `app` -> the `ip`, and a **TXT** record `asuid.app` -> the `verificationId`. (A **CNAME** `app` -> the web app's generated address works instead of the A record, and does not break if the IP ever changes.) Wait until it resolves: `nslookup app.nichotan.com`.
4. In the portal: Container App `nichotan-web` -> Custom domains -> Add custom domain -> your domain -> **Managed certificate** -> validate -> Add. Wait for the certificate to show *Succeeded*.
5. Get the certificate's resource id:
   ```powershell
   az containerapp env certificate list -g nichotan-prod -n nichotan-env --query "[].{name:name, id:id}" -o table
   ```
6. In GitHub (environment `production`) add variables `CUSTOM_DOMAIN` = `app.nichotan.com` and `CUSTOM_DOMAIN_CERT_ID` = that id. Re-run the workflow: from now on every deployment keeps the domain, and email links and the allowed origin use `https://app.nichotan.com`.

**Email.** In Azure: the Email Communication Service → Domains → Add custom domain → add the SPF, DKIM and verification DNS records shown → verify. Connect it to the Communication Service, then change the sender: set `Email__Acs__FromAddress` (in `infra/main.bicep`, `Email__Acs__FromAddress`) to an address on the verified domain, e.g. `no-reply@yourdomain`.

### Sending from your own mailboxes (two senders)

Nichotan sends from two addresses, chosen per email:

| Sender | Example | Used for |
| --- | --- | --- |
| **Automated** | `DoNotReply@nichotan.com` | Account links (confirm email, reset password, staff invitation) and every notice to staff |
| **Info** | `info@nichotan.com` | Emails to a student about their own case, where a reply is welcome: form reopened, document needs attention, offer available, visa submitted, pre-departure checklist ready, biometrics reminder |

Which template uses which is decided in `EmailTemplates.cs` and checked by a test, so a new template cannot be added without choosing. If the Info address is not set, **everything is sent from the Automated address**, so nothing breaks while it is being set up. Automated mail carries a `Reply-To` of the Info address so a reply to a no-reply address is not lost.

To send through mailboxes at your domain host:

| GitHub setting | Value |
| --- | --- |
| Variable `SMTP_HOST` | the host's SMTP server, e.g. `mail.nichotan.com` (the app speaks port **587** with STARTTLS, not 465) |
| Variable `SMTP_USERNAME` / Secret `SMTP_PASSWORD` | login of the Automated mailbox |
| Variable `SMTP_FROM_ADDRESS` | `DoNotReply@nichotan.com` (empty = the username) |
| Variable `SMTP_REPLY_TO` | `info@nichotan.com` |
| Variable `SMTP_INFO_FROM_ADDRESS` | `info@nichotan.com` |
| Variable `SMTP_INFO_USERNAME` / Secret `SMTP_INFO_PASSWORD` | only if the Info mailbox has its own login. Leave both empty if the host lets the Automated login send as `info@`. Give both or neither: a half-given pair is ignored |

Check the host allows **sending as** the Info address with whichever login you use; some hosts reject a `From` that differs from the login. The admin **Messages** page shows, for every email, whether it went from the automated or the info address, so a misbehaving mailbox is easy to spot. With Azure Communication Services instead, add `info@` as a MailFrom address on the verified domain and set `EMAIL_INFO_FROM_ADDRESS` and `EMAIL_REPLY_TO`.

## Reading scanned paper forms

The deployment creates an Azure Document Intelligence resource and gives the API's managed identity the *Cognitive Services User* role on it (no keys: key sign-in is turned off on the resource). The API gets its address as `DocumentReading__Endpoint`, and the paper form page then shows **Read the scan** (BR-4.22). It is charged per page read, with no fixed monthly fee.

- **Region.** Scans are sent to the resource's region: the resource group's, unless you pass `documentReadingLocation`. Pick one that suits your data-residency position; not every region offers the service.
- **Turning it off.** Pass `deployDocumentReading=false`. The page then works as plain manual entry.
- **The model.** It starts with Azure's general `prebuilt-layout` model, which reads the form's printed labels, ticked boxes and school tables. Handwriting is read less reliably than print, and staff check every field either way. If it misreads too much, a custom model can be trained on scanned Nichotan forms in Document Intelligence Studio: name each field after its form path (e.g. `personal.firstName`, `academic.highSchools.0.name`) and each checkbox `path=Option` (e.g. `personal.gender=Female`), then set `DocumentReading__ModelId` to the model's id.

**Trying it from a local API.** After a deployment, give your own Azure account the role, sign in, and point the local API at the resource:

```bash
DI=$(az cognitiveservices account list -g $RG --query "[?kind=='FormRecognizer'] | [0].id" -o tsv)
az role assignment create --role "Cognitive Services User" --scope "$DI"   --assignee-object-id "$(az ad signed-in-user show --query id -o tsv)" --assignee-principal-type User
az login   # the local API signs in as you
export DocumentReading__Endpoint=$(az resource show --ids "$DI" --query properties.endpoint -o tsv)
```

(Or pass `documentReadingDeveloperPrincipalId` to the Bicep deployment to have it create the same assignment.)

Role assignments can take a few minutes to apply. Only read test scans, or real ones the student has agreed to, and never commit them.

**How the API signs in to Azure.** Inside Azure (where Container Apps sets `IDENTITY_ENDPOINT`) it uses its managed identity. Anywhere else it skips managed identity and falls through to your `az login`, so a local API doesn't stall on an Azure-only sign-in check. Blob storage signs in the same way.

**Production status (2026-12-08).** The resource `nichotan-docread-sqh4covlvpsyy` was created ahead of time in `nichotan-prod` (South Africa North) with the same name and settings the Bicep uses, so the next deployment adopts it rather than making a second one. The production API is given its role, and its `DocumentReading__Endpoint`, by that next deployment; until then **Read the scan** doesn't show in production. Don't create the API's role assignment by hand: the deployment would then fail with a conflict.

## Running it day to day

- **Logs:** Azure portal → the Container App → Log stream, or Log Analytics (`ContainerAppConsoleLogs_CL`). Failed emails are also in the app's Messages page.
- **Health:** the API's `/health/ready` checks database and storage; the platform restarts the container if `/health/live` fails.
- **Backups:** PostgreSQL keeps 14 days of point-in-time restore (portal → the server → Restore). Documents have 14-day soft delete (storage account → Data protection).
- **Cost:** the always-on items are the PostgreSQL server, the container registry, and one API replica plus one or two web replicas. Check *Cost Management* after the first week.
- **Delete everything:** `az group delete --name $RG` removes the whole environment and all data. There is no undo.

## Before real student data goes in

See "Trade-offs and known gaps" in the ADR: private networking for the database, malware scanning of uploads, your own sender domain, and confirming the QuestPDF licence and the Canada/Germany document lists.

## Trying the containers locally

```bash
docker compose up -d                      # Postgres, S3, Azurite, Mailpit
docker build -t nichotan-api backend
docker build -t nichotan-web frontend
```

Run the API with the environment variables in `.env.example`; run the web image with `-e API_HOST=<api host:port> -e API_SCHEME=http` to forward `/api` to a local API.

## The public website's contact form

The marketing website (www.nichotan.com, built from `website/`) sends its "Send a Message" form to `https://app.nichotan.com/api/enquiries/website`, so the API has to allow calls from the website's address. The Bicep parameter `websiteOrigins` (default `https://www.nichotan.com` and `https://nichotan.com`) adds them to `Cors__AllowedOrigins`. Change it if the website is served from another address, then redeploy. The same `Enquiries:NotifyEmail` setting decides who is emailed about new messages.

### Events on the website

The website's "Upcoming events" band and Events page read `GET https://app.nichotan.com/api/events` from the browser, so the API has to allow the website's address (the same `websiteOrigins` setting as the contact form). The events feature adds one table (`PublicEvents`) in a purely additive migration, and posters are kept in the same object storage as documents under `events/`. Deploy the API first; until then the website simply shows no events.

## The public website (www.nichotan.com)

The marketing website in `website/` is deployed **separately** from the app, on Azure Static Web Apps (free plan), by its own pipeline, `.github/workflows/website.yml`.

- A change under `website/` checks and deploys only the website. A change to the app or API does not touch it, and `deploy.yml` ignores website-only pushes.
- Pull requests run the checks (lint, typecheck, build, Bicep) and do not deploy. A push to `main` deploys, using the same Azure login and `production` environment as the app. No new GitHub secret is needed: the deployment token is read from Azure while the job runs.
- The first run creates the Static Web App (`infra/website.bicep`, named `nichotan-website`, in the existing resource group). Its generated address (shown on the run summary) works straight away for checking the site.
- A rollback is a revert of the website change on `main`, or re-running an earlier successful run.

**Order matters the first time.** The contact form calls the app's API, which only accepts calls from addresses listed in `websiteOrigins` (see above). Deploy the API change first, then the website, then switch DNS.

### Attaching www.nichotan.com

1. In the Azure portal, open the Static Web App, then **Custom domains** > **Add** > **Custom domain on other DNS**, and enter `www.nichotan.com`.
2. Azure shows a CNAME record. Give it to Utande: host `www`, pointing to the site's generated address. Do not change any other record (MX, SPF/TXT, DKIM, `app`, `asuid.app`): email and the app depend on them.
3. Wait for the domain to show **Ready**. Azure issues and renews the HTTPS certificate itself.
4. **The bare address (nichotan.com)** cannot be a CNAME. Either ask Utande whether they can redirect `nichotan.com` to `https://www.nichotan.com` (web or URL forwarding), or, if they support ALIAS/ANAME records, add `nichotan.com` as a second custom domain in the portal and follow the TXT-record steps it shows. If neither is possible, the website still works on `www`; only the bare address would not.
5. Lowering the DNS TTL a day before the switch makes it, and any rollback, quick.

