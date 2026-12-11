import { Link } from 'react-router-dom'

const email = 'enquiries@nichotan.com'

function H({ children }: { children: React.ReactNode }) {
  return <h2 className="mt-10 text-xl font-semibold text-foreground">{children}</h2>
}

function List({ children }: { children: React.ReactNode }) {
  return <ul className="mt-3 list-disc space-y-2 pl-6">{children}</ul>
}

/** The privacy policy for the student app. Public: people must be able to read it before they register. */
export default function Privacy() {
  const mail = (
    <a className="underline" href={`mailto:${email}`}>
      {email}
    </a>
  )
  return (
    <main className="mx-auto max-w-3xl px-4 py-10 leading-relaxed text-muted-foreground [&_p]:mt-3 [&_strong]:text-foreground">
      <Link to="/" className="text-sm font-medium text-primary hover:underline">
        ← Back to home
      </Link>
      <h1 className="mt-6 text-3xl font-bold text-foreground">Privacy Policy: Nicho Tan student app</h1>
      <p>Last updated: 10 December 2026</p>
      <p>
        Nicho Tan Consulting (“Nicho Tan”, “we”), 59 Vanpraagh, Milton Park, Harare, Zimbabwe, uses this app to help
        students apply to study abroad, get a visa and prepare to travel. We are responsible for the personal information
        held in it.
      </p>

      <H>What we collect</H>
      <List>
        <li>
          <strong>Your account:</strong> name, email address, phone number and password (stored only in scrambled form, so
          nobody can read it).
        </li>
        <li>
          <strong>Your application form:</strong> gender, date of birth, citizenship, home address, phone numbers, chosen
          country, institutions and programmes, and your school and study history.
        </li>
        <li>
          <strong>Next of kin:</strong> their name, email and phone number. Please tell them you have given us these.
        </li>
        <li>
          <strong>Your signature:</strong> the signature you draw, the name you type, the time and your IP address. If you
          signed on paper, a scan of that form.
        </li>
        <li>
          <strong>Documents:</strong> such as your passport, academic certificates and transcripts, proof of funds and
          bank statements, payment receipts, offer and acceptance letters, police clearance and medical information, as
          your application or visa requires.
        </li>
        <li>
          <strong>Your case:</strong> admission applications and decisions, deposits, visa and biometrics progress,
          outcomes, checklists and staff notes.
        </li>
        <li>
          <strong>Enquiries:</strong> your contact details, qualification, interests and message, if you send an enquiry
          without an account.
        </li>
        <li>
          <strong>Security records:</strong> sign-ins and important actions, with the time and IP address.
        </li>
      </List>
      <p>
        Most of this comes from you. Our staff may also enter it for you, for example when you visit our office or fill in
        a paper form.
      </p>

      <H>How we use it</H>
      <List>
        <li>To prepare and manage your applications to schools, colleges and universities.</li>
        <li>To help with your visa application and your preparation to travel.</li>
        <li>To email you about your account and your case, and to remind you of steps that are due.</li>
        <li>To keep the app secure, and to report on our own work.</li>
        <li>To meet legal obligations.</li>
      </List>
      <p>
        We use your information because you have asked us to help you and agreed to it, and where the law requires or our
        legitimate interests (such as security) allow. We do not sell it, and we do not use automated decision-making to
        decide anything about your application or visa.
      </p>

      <H>Who we share it with</H>
      <List>
        <li>
          <strong>Schools, colleges and universities</strong> you are applying to.
        </li>
        <li>
          <strong>Immigration and visa authorities, and visa application or biometrics centres,</strong> for your visa
          application.
        </li>
        <li>
          <strong>Microsoft Azure,</strong> which hosts the app, stores your documents and sends email. Where we use it to
          read a scanned paper form, the scan is processed by Microsoft’s document reading service and our staff check the
          result.
        </li>
        <li>
          <strong>Our email provider,</strong> to deliver messages to you.
        </li>
        <li>
          <strong>Authorities</strong> where the law requires us to.
        </li>
      </List>
      <p>
        Our staff may also contact you on WhatsApp, for example with a list of documents still needed and a link to sign
        in. WhatsApp’s own privacy policy applies to those messages.
      </p>

      <H>Transfers to other countries</H>
      <p>
        Studying abroad means sending your information abroad: to the institutions and authorities in the country you
        choose, such as Canada or Germany. Our service providers may also store or process it outside Zimbabwe. By
        applying through us you agree to these transfers.
      </p>

      <H>Cookies</H>
      <p>
        The app uses one cookie, which keeps you signed in for up to 14 days. It is necessary for the app to work. We do
        not use advertising or tracking cookies in the app.
      </p>

      <H>How we protect it</H>
      <p>
        Connections are encrypted. Documents are kept in private storage, and only you and authorised Nicho Tan staff can
        open them. Staff access depends on their role, staff accounts use an extra sign-in step, and important actions are
        recorded. Keep your password to yourself and tell us if you think someone else has used your account.
      </p>

      <H>How long we keep it</H>
      <p>
        We keep your records for as long as we are helping you, and afterwards for as long as we need them for legal,
        record-keeping or dispute reasons. You can ask us to delete them. Deleted files and backups can take a few weeks
        to disappear completely, and we may have to keep some records where the law requires it.
      </p>

      <H>Students under 18</H>
      <p>
        If you are under 18, for example applying to high school abroad, a parent or guardian must agree before you
        register or send us information, and they can use the rights below on your behalf.
      </p>

      <H>Your rights</H>
      <p>
        You can ask for a copy of your information, ask us to correct or delete it, object to or limit how we use it, or
        withdraw your consent. If you withdraw consent we may not be able to continue your application. Email {mail}. If
        you are not satisfied with our answer, you can complain to the data protection authority in your country. In
        Zimbabwe this is the Postal and Telecommunications Regulatory Authority (POTRAZ).
      </p>

      <H>Changes</H>
      <p>We will post any changes on this page and update the date at the top.</p>

      <H>Contact us</H>
      <p>
        Nicho Tan Consulting, 59 Vanpraagh, Milton Park, Harare, Zimbabwe. Email {mail}.
      </p>
    </main>
  )
}
