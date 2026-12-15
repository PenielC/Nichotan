import { Link } from 'react-router-dom'

const email = 'enquiries@nichotan.com'

function H({ children }: { children: React.ReactNode }) {
  return <h2 className="mt-10 text-xl font-semibold text-foreground">{children}</h2>
}

function List({ children }: { children: React.ReactNode }) {
  return <ul className="mt-3 list-disc space-y-2 pl-6">{children}</ul>
}

/** The terms of use for the student app. Public: people must be able to read them before they register. */
export default function Terms() {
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
      <h1 className="mt-6 text-3xl font-bold text-foreground">Terms and Conditions: Nicho Tan student app</h1>
      <p>Last updated: 15 December 2026</p>
      <p>
        These terms are an agreement between you and Nicho Tan Consulting (“Nicho Tan”, “we”), 59 Vanpraagh, Milton Park,
        Harare, Zimbabwe. They apply when you use this app. By creating an account or using one we set up for you, you
        agree to them.
      </p>

      <H>What we do</H>
      <p>
        We are counsellors. We guide you as you apply to study abroad, apply for a visa or study permit, and prepare to
        travel, and help you put your applications together. The app lets you fill in and sign your application form,
        upload documents, and follow your progress.
      </p>
      <p>
        <strong>You submit your own applications.</strong> You create your own account with each school, college or
        university and apply yourself, and you submit your own visa application and book your own biometrics
        appointment. We do not submit them for you.
      </p>
      <p>
        We are a consultancy. We are not a school, college or university, and we are not a government or immigration
        authority.
      </p>

      <H>No guarantee of admission or visa</H>
      <List>
        <li>Institutions decide whether to admit you. Immigration authorities decide whether to give you a visa.</li>
        <li>We cannot guarantee an offer, a visa, a scholarship, a job, permanent residency or how long anything takes.</li>
        <li>Their requirements, fees and deadlines can change without notice to us.</li>
      </List>

      <H>Who can use the app</H>
      <p>
        If you are under 18, a parent or guardian must agree to these terms before you register, and is responsible with
        you for keeping to them.
      </p>

      <H>Your account</H>
      <List>
        <li>Give your own, accurate details and keep them up to date.</li>
        <li>Keep your password to yourself. Do not let anyone else use your account.</li>
        <li>Tell us straight away if you think someone else has used it.</li>
      </List>

      <H>What you must do</H>
      <List>
        <li>
          <strong>Tell the truth.</strong> Everything you give us must be true and complete. False or altered documents can
          lead to refusal, withdrawal of an offer or visa, or a ban from applying again, and we will stop helping you.
        </li>
        <li>
          <strong>Send things on time.</strong> We are not responsible for a missed deadline or intake caused by late or
          missing information, documents or payments.
        </li>
        <li>
          <strong>Check your application.</strong> Read it carefully before you sign. Signing locks the form.
        </li>
        <li>
          <strong>Follow the rules of the institution and country</strong> you are applying to, including any conditions on
          your offer or visa.
        </li>
      </List>

      <H>Our partner institutions</H>
      <p>
        We recruit students for partner institutions in Canada, Germany, Malaysia, the United Kingdom and the United
        States. When you apply to one of them, you may name Nicho Tan as your agent or adviser on your application. If you
        do, you allow the institution to tell us the status and outcome of your application and allow us to discuss it with them. You stay
        responsible for what your applications say.
      </p>

      <H>Fees and payments</H>
      <List>
        <li>
          Tuition, deposits, application fees, visa and biometrics fees, medical examinations, travel and living costs are
          yours to pay. The institution, authority or provider you pay sets the amount and decides about refunds.
        </li>
        <li>A deposit or tuition payment is between you and the institution.</li>
        <li>
          If we charge a fee for our own services, we will tell you the amount, what it covers and whether any of it can be
          refunded, before you pay.
        </li>
        <li>The app does not take payments.</li>
      </List>

      <H>What you see in the app</H>
      <p>
        Our staff enter your progress from what we receive. The app is not connected live to any institution or immigration
        authority, so there can be a delay. The official letter or decision from the institution or authority is what
        counts.
      </p>
      <p>
        Checklists, reminders and pre-departure lists are there to help you. They are not legal advice and may not cover
        everything. Check the official requirements for your country and institution.
      </p>

      <H>Documents you upload</H>
      <p>
        Only upload documents that are yours or that you have permission to share. You still own them. You allow us to
        store and copy them as needed to guide you. We may ask you to send a clearer or newer copy. Keep your
        own originals: the app is not a place to keep your only copy.
      </p>

      <H>Using the app properly</H>
      <p>
        Do not use the app for anything unlawful, try to see other people’s information, upload harmful files, or try to
        break or get around its security.
      </p>

      <H>Messages</H>
      <p>
        We will email you about your account and your case, and our staff may contact you by phone or WhatsApp. Please
        read our messages, as some of them have deadlines. You can ask us not to use WhatsApp.
      </p>

      <H>Ending the service</H>
      <p>
        You can stop using our services at any time by emailing {mail}. We may suspend or close your account, or stop
        helping you, if you seriously break these terms, give false information or abuse our staff. Ending the service
        does not cancel anything you have already agreed with an institution or authority, or any amount you already owe.
        Our <Link to="/privacy" className="underline">Privacy Policy</Link> explains what happens to your records.
      </p>

      <H>Our responsibility</H>
      <p>
        We will provide our services with reasonable care and skill. We can’t promise the app will always be available or
        free of errors. As far as the law allows, we are not responsible for:
      </p>
      <List>
        <li>decisions, delays or mistakes by institutions, immigration authorities, visa centres or other providers;</li>
        <li>problems caused by information or documents that were wrong, late or missing;</li>
        <li>events outside our reasonable control, such as strikes, travel restrictions, rule changes or network failures.</li>
      </List>
      <p>
        Nothing in these terms removes a right you have under the law that cannot be removed, or limits responsibility for
        fraud, or for death or personal injury caused by negligence.
      </p>

      <H>Your information</H>
      <p>
        Our{' '}
        <Link to="/privacy" className="underline">
          Privacy Policy
        </Link>{' '}
        explains what we collect, who we share it with and your rights.
      </p>

      <H>Changes</H>
      <p>
        We may update these terms. We will post the new version on this page, change the date at the top, and tell you
        about important changes. If you don’t accept them, you can stop using our services.
      </p>

      <H>Complaints and law</H>
      <p>
        If something goes wrong, email {mail} so we can try to put it right. These terms are governed by the law of
        Zimbabwe, and the courts of Zimbabwe deal with any dispute we can’t settle between us.
      </p>

      <H>Contact us</H>
      <p>Nicho Tan Consulting, 59 Vanpraagh, Milton Park, Harare, Zimbabwe. Email {mail}.</p>
    </main>
  )
}
