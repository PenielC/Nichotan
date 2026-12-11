import type { Metadata } from "next";
import Link from "next/link";
import PageHero from "@/components/PageHero";
import Section from "@/components/Section";
import { site } from "@/content/site";

export const metadata: Metadata = {
  title: "Cookie Policy",
  description: "The cookies used on www.nichotan.com and how to control them.",
  alternates: { canonical: "/cookie-policy/" },
};

function H({ children }: { children: React.ReactNode }) {
  return <h2 className="mt-10 text-xl font-semibold text-ink">{children}</h2>;
}

const cookies = [
  {
    who: "Google Analytics",
    what: "Cookies such as _ga and _ga_ followed by an ID. They tell visitors apart so we can count visits and see which pages are used.",
    howLong: "Up to 2 years",
  },
  {
    who: "LeadConnector (HighLevel)",
    what: "Cookies and browser storage used by the chat window and the event registration forms, to keep your conversation and form working.",
    howLong: "Set by LeadConnector",
  },
  {
    who: "Google Maps",
    what: "Cookies Google may set when the map on our contact page loads.",
    howLong: "Set by Google",
  },
];

export default function CookiePolicy() {
  return (
    <>
      <PageHero title="Cookie Policy" />
      <Section>
        <article className="mx-auto max-w-3xl leading-relaxed text-muted [&_p]:mt-3">
          <p>Last updated: 11 December 2026</p>
          <p>
            This policy explains how Nicho Tan Consulting uses cookies on www.nichotan.com. For how we handle personal
            information generally, see our <Link className="underline" href="/privacy-policy/">Privacy Policy</Link>.
          </p>

          <H>What cookies are</H>
          <p>
            Cookies are small files a website saves in your browser. Similar technology, such as browser storage, does the
            same job, and this policy covers both.
          </p>

          <H>Cookies used on this website</H>
          <p>These are set by services we use on the website. We don&apos;t use cookies to sell advertising.</p>
          <div className="mt-4 overflow-x-auto">
            <table className="w-full border-collapse text-left text-sm">
              <thead>
                <tr className="text-ink">
                  <th scope="col" className="border border-line bg-wash p-3">Service</th>
                  <th scope="col" className="border border-line bg-wash p-3">What it is for</th>
                  <th scope="col" className="border border-line bg-wash p-3">How long it lasts</th>
                </tr>
              </thead>
              <tbody>
                {cookies.map((c) => (
                  <tr key={c.who}>
                    <th scope="row" className="border border-line p-3 align-top font-semibold text-ink">{c.who}</th>
                    <td className="border border-line p-3 align-top">{c.what}</td>
                    <td className="border border-line p-3 align-top">{c.howLong}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <H>Your choice</H>
          <p>
            When you first visit, we ask whether you accept cookies. Google Analytics and the chat window only load if you
            press <strong>Accept</strong>. If you press <strong>Decline</strong>, they stay off. You can change your answer
            at any time with <strong>Cookie settings</strong> at the foot of any page. We save your answer in your browser
            so we don&apos;t have to ask again.
          </p>
          <p>
            The map on our contact page and our event registration forms load when you open those pages, whatever you
            chose, because they are part of the page you asked for. They may set cookies of their own.
          </p>

          <H>How to control cookies</H>
          <p>
            You can block or delete cookies in your browser&apos;s settings. To stop Google Analytics on every website, you
            can install Google&apos;s{" "}
            <a className="underline" href="https://tools.google.com/dlpage/gaoptout" target="_blank" rel="noopener noreferrer">Analytics opt-out add-on</a>.
            The website still works without cookies, though some forms may not.
          </p>

          <H>Changes</H>
          <p>We will post any changes on this page and update the date at the top.</p>

          <H>Contact us</H>
          <p>
            Questions about cookies? Email <a className="underline" href={`mailto:${site.email}`}>{site.email}</a>.
          </p>
        </article>
      </Section>
    </>
  );
}
