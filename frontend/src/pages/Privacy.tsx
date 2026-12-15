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
      <p>Last updated: 15 December 2026</p>
      <p>
        Nicho Tan Consulting (“Nicho Tan”, “we”), 59 Vanpraagh, Milton Park, Harare, Zimbabwe, uses this app to guide
        students who are applying to study abroad, applying for a visa and preparing to travel. We are responsible for the personal information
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
          <strong>Paper copies:</strong> if you give us paper forms or copies of documents, we keep them only until your
          application process is complete (see “How long we keep it”).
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
        <li>To guide you as you prepare your applications to schools, colleges and universities.</li>
        <li>To guide you through your visa application and your preparation to travel.</li>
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
      <p>
        We do not submit applications for you. You create your own account with each school, college or university and
        apply yourself, and you submit your own visa application and book your own biometrics appointment.
      </p>
      <p>
        We recruit students for our partner institutions. If you name Nicho Tan as your agent or adviser on an
        application, the institution may tell us the status and outcome of your application and we may discuss it with them, sharing only
        what that needs.
      </p>
      <p>We share your information with:</p>
      <List>
        <li>
          <strong>Microsoft Azure,</strong> which hosts the app, stores your documents and sends email. Where we use it to
          read a scanned paper form, the scan is processed by Microsoft’s document reading service and our staff check the
          result.
        </li>
        <li>
          <strong>Our email provider,</strong> to deliver messages to you: Microsoft Azure (which keeps its email records in
          Europe) or our own mail host.
        </li>
        <li>
          <strong>Authorities</strong> where the law requires us to.
        </li>
      </List>
      <p>
        Our staff may also contact you on WhatsApp, for example with a list of documents still needed and a link to sign
        in. WhatsApp’s own privacy policy applies to those messages.
      </p>
      <p>
        Our public website,{' '}
        <a className="underline" href="https://www.nichotan.com/privacy-policy/">
          www.nichotan.com
        </a>
        , has its own privacy policy. It uses Google Analytics and Google Maps (only after you accept cookies) and
        LeadConnector for event registration forms and chat.
      </p>

      <H>Transfers to other countries</H>
      <p>
        The app is hosted on Microsoft Azure in South Africa, because Azure has no data centre in Zimbabwe, so your
        information and documents are stored there. Records of the emails we send you are kept in Europe. Our partner
        institutions are in Canada and Germany; if you name us as your agent or adviser, we share only what is needed. You
        send your applications and visa application abroad yourself. We record the legal basis and safeguards for our
        transfers and obtain any authorisation that Zimbabwean law requires.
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
        We keep your records in the app for as long as we are helping you, and afterwards for as long as we need them for
        legal, record-keeping or dispute reasons. We are setting fixed periods for how long each kind of record is kept,
        and will publish them on this page. You can ask us to delete your records. Deleted files and backups can take a
        few weeks to disappear completely, and we may have to keep some records where the law requires it.
      </p>
      <p>
        Paper copies are different. We keep them locked away only until your application process is complete: when you
        withdraw, when you arrive at your institution, or when your case is closed (for example after a rejected
        application or a refused visa). Our staff then burn them. We keep a record that they were destroyed, and your
        records in the app stay as described above.
      </p>

      <H>Students under 18</H>
      <p>
        If you are under 18, for example applying to high school abroad, a parent or guardian must agree before you
        register or send us information. We take reasonable steps to check your age and to involve your parent or
        guardian, and may ask for their written authority where the law or the institution requires it. They can use the
        rights below on your behalf, and we will still respect your own rights and interests.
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
