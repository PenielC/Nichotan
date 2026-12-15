import type { Metadata } from "next";
import Link from "next/link";
import PageHero from "@/components/PageHero";
import Section from "@/components/Section";
import { site } from "@/content/site";

export const metadata: Metadata = {
  title: "Terms and Conditions",
  description: "The terms for using www.nichotan.com, the website of Nicho Tan Consulting.",
  alternates: { canonical: "/terms-and-conditions/" },
};

function H({ children }: { children: React.ReactNode }) {
  return <h2 className="mt-10 text-xl font-semibold text-ink">{children}</h2>;
}

function List({ children }: { children: React.ReactNode }) {
  return <ul className="mt-3 list-disc space-y-2 pl-6">{children}</ul>;
}

export default function TermsAndConditions() {
  const mail = <a className="underline" href={`mailto:${site.email}`}>{site.email}</a>;
  return (
    <>
      <PageHero title="Terms and Conditions" />
      <Section>
        <article className="mx-auto max-w-3xl leading-relaxed text-muted [&_p]:mt-3 [&_strong]:text-ink">
          <p>Last updated: 15 December 2026</p>
          <p>
            These terms apply when you use <strong>www.nichotan.com</strong>, run by Nicho Tan Consulting (“Nicho Tan”,
            “we”), 59 Vanpraagh, Milton Park, Harare, Zimbabwe. By using the website you agree to them. If you don’t agree,
            please don’t use it. Our student app has its own terms, which you see when you create an account.
          </p>

          <H>What the website is for</H>
          <p>
            The website tells you about studying abroad and the help we offer, lets you send us a message, and lets you
            register for events. Using it, or sending us an enquiry, does not make you our client and does not commit you or
            us to anything.
          </p>

          <H>Our role</H>
          <p>
            We are counsellors. We guide students and help them prepare their applications, but students submit their own
            applications to institutions and their own visa applications. We recruit students for our partner institutions,
            and a student may name us as their agent or adviser on an application to one of them.
          </p>

          <H>Information on the website</H>
          <List>
            <li>It is general information, not legal or immigration advice for your own situation.</li>
            <li>
              Courses, fees, entry requirements, deadlines, scholarships and visa rules are set by institutions and
              governments, and they change. Check the official source before you rely on them or pay anything.
            </li>
            <li>
              Opportunities to work while studying, to work after graduating or to obtain permanent residency depend on each
              country’s rules and are not guaranteed.
            </li>
          </List>

          <H>No guarantee of admission or visa</H>
          <p>
            Institutions decide who they admit, and immigration authorities decide who gets a visa or study permit. We
            cannot guarantee either, or how long a decision will take.
          </p>

          <H>Events</H>
          <p>
            Please give accurate details when you register. Dates, venues and those attending may change, and an event may be
            cancelled. We are not responsible for travel or other costs you spend because of a change.
          </p>

          <H>Using the website properly</H>
          <p>You must not:</p>
          <List>
            <li>use it for anything unlawful, or send false, abusive or misleading messages;</li>
            <li>pretend to be someone else, or send another person’s details without their permission;</li>
            <li>try to get into parts of it you are not allowed to, disrupt it, or send spam or harmful software;</li>
            <li>copy it in bulk using automated tools without our written permission.</li>
          </List>

          <H>Our content</H>
          <p>
            The text, design, logos and images on the website belong to us or to those who let us use them. You may view and
            share pages for your own use. Please ask us before using our content commercially or using our name or logo.
          </p>

          <H>Other websites and services</H>
          <p>
            The website links to, or includes services from, other organisations, such as maps, chat, registration forms,
            social media and institution websites. Their own terms apply, and we are not responsible for their content.
          </p>

          <H>Our responsibility</H>
          <p>
            We take care to keep the website accurate and available, but we can’t promise that it will always be free of
            errors or interruptions. As far as the law allows, we are not responsible for loss that comes from relying on
            general information on the website or from not being able to use it. Nothing in these terms removes a right you
            have under the law that cannot be removed, or limits responsibility for fraud, or for death or personal injury
            caused by negligence.
          </p>

          <H>Privacy and cookies</H>
          <p>
            Our <Link className="underline" href="/privacy-policy/">Privacy Policy</Link> explains how we handle your
            information, and our <Link className="underline" href="/cookie-policy/">Cookie Policy</Link> explains cookies.
          </p>

          <H>Changes</H>
          <p>
            We may update these terms. We will post the new version on this page and change the date at the top. It applies
            from the time we post it.
          </p>

          <H>Law</H>
          <p>These terms are governed by the law of Zimbabwe, and the courts of Zimbabwe deal with any dispute about them.</p>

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
