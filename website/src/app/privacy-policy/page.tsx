import type { Metadata } from "next";
import Link from "next/link";
import PageHero from "@/components/PageHero";
import Section from "@/components/Section";
import { site } from "@/content/site";

export const metadata: Metadata = {
  title: "Privacy Policy",
  description: "How Nicho Tan Consulting collects, uses and protects personal information on www.nichotan.com.",
  alternates: { canonical: "/privacy-policy/" },
};

const appPolicy = `${site.apiBase}/privacy`;

function H({ children }: { children: React.ReactNode }) {
  return <h2 className="mt-10 text-xl font-semibold text-ink">{children}</h2>;
}

function List({ children }: { children: React.ReactNode }) {
  return <ul className="mt-3 list-disc space-y-2 pl-6">{children}</ul>;
}

export default function PrivacyPolicy() {
  const mail = <a className="underline" href={`mailto:${site.email}`}>{site.email}</a>;
  return (
    <>
      <PageHero title="Privacy Policy" />
      <Section>
        <article className="mx-auto max-w-3xl leading-relaxed text-muted [&_p]:mt-3 [&_strong]:text-ink">
          <p>Last updated: 10 December 2026</p>
          <p>
            Nicho Tan Consulting (&quot;Nicho Tan&quot;, &quot;we&quot;) helps students apply to study abroad. We are based at
            59 Vanpraagh, Milton Park, Harare, Zimbabwe. This policy explains what happens to your personal information when
            you use <strong>www.nichotan.com</strong>. If you create an account or apply through our application system, the{" "}
            <a className="underline" href={appPolicy}>student app privacy policy</a> also applies.
          </p>

          <H>What we collect</H>
          <List>
            <li><strong>Messages you send us.</strong> Your name, email address, phone number (if you give it) and your message.</li>
            <li><strong>Event registrations.</strong> The details you type into an event registration form.</li>
            <li><strong>Chat.</strong> What you write in the chat window, and any contact details you give there.</li>
            <li><strong>Visit information.</strong> Pages viewed, approximate location, device and browser type, and your IP address, collected by cookies and similar technology.</li>
          </List>

          <H>How we use it</H>
          <List>
            <li>To answer your questions and follow up on your enquiry.</li>
            <li>To register you for events and tell you about arrangements for them.</li>
            <li>To see how the website is used, so we can improve it.</li>
            <li>To protect the website against spam and abuse.</li>
          </List>
          <p>
            We rely on your consent when you send us your details, and on our legitimate interest in running and protecting our
            website. We do not sell your personal information.
          </p>

          <H>Services we use that receive information</H>
          <List>
            <li><strong>Google Analytics</strong> measures visits to the website.</li>
            <li><strong>Google Maps</strong> shows the map to our office.</li>
            <li><strong>LeadConnector (HighLevel)</strong> provides the chat window and the event registration forms.</li>
            <li><strong>ICEF</strong> supplies the accreditation badge image shown at the foot of each page.</li>
            <li><strong>Microsoft Azure</strong> hosts the website and the system that receives your contact messages.</li>
          </List>
          <p>
            These providers may process information in countries outside Zimbabwe, under their own privacy terms. Links to
            Facebook, Instagram, LinkedIn and other sites take you away from our website, and their policies apply there.
          </p>
          <p>
            If you register for an event hosted with a university or college, we may share your registration details with
            that institution.
          </p>

          <H>Cookies</H>
          <p>
            Google Analytics and the chat and registration tools store cookies or similar data in your browser. You can block
            or delete cookies in your browser settings, or use Google&apos;s{" "}
            <a className="underline" href="https://tools.google.com/dlpage/gaoptout" target="_blank" rel="noopener noreferrer">Analytics opt-out add-on</a>.
            The website still works if you do, though the chat and some forms may not.
          </p>

          <H>How long we keep it</H>
          <p>
            We keep enquiries and registrations for as long as we need them to help you and to keep a proper record of our
            work, or longer where the law requires. You can ask us to delete them.
          </p>

          <H>Security</H>
          <p>
            Information is sent over encrypted (HTTPS) connections, and only the staff who need it can see your messages.
            No system is completely secure, so please don&apos;t send passports, bank statements or other sensitive documents
            through the contact form or chat.
          </p>

          <H>Children</H>
          <p>If you are under 18, please ask a parent or guardian before sending us your details.</p>

          <H>Your rights</H>
          <p>
            You can ask us for a copy of your information, ask us to correct or delete it, object to how we use it, or
            withdraw your consent. Email {mail}. If you are not satisfied with our answer, you can complain to the data
            protection authority in your country. In Zimbabwe this is the Postal and Telecommunications Regulatory Authority
            (POTRAZ).
          </p>

          <H>Changes</H>
          <p>We will post any changes on this page and update the date at the top.</p>

          <H>Contact us</H>
          <p>
            Nicho Tan Consulting, 59 Vanpraagh, Milton Park, Harare, Zimbabwe. Email {mail}, or use our{" "}
            <Link className="underline" href="/contact-us/">contact page</Link>.
          </p>
        </article>
      </Section>
    </>
  );
}
