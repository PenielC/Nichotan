import type { Metadata } from "next";
import Image from "next/image";
import LeadConnectorForm from "@/components/LeadConnectorForm";
import PartnerLogos from "@/components/PartnerLogos";
import Section, { Heading } from "@/components/Section";

// Everything that changes from one fair to the next lives here.
const fair = {
  name: "2027 Study Abroad Fair",
  dateLong: "Thursday 14 January 2027",
  dateShort: "14 January 2027",
  time: "9:30 AM to 4:00 PM",
  venue: "Celebration Centre",
  address: "162 Swan Drive, Borrowdale Road, Harare",
  formId: "fvy2qMfaXRIEjfskx8Ds",
  formName: "Celebration Fair Registration",
  formHeight: 1668,
};

// Harare is UTC+2 all year, so 9:30 AM to 4:00 PM is 07:30 to 14:00 UTC.
const calendarUrl =
  "https://calendar.google.com/calendar/render?action=TEMPLATE" +
  `&text=${encodeURIComponent(fair.name + " (Nicho Tan Consulting)")}` +
  "&dates=20270114T073000Z/20270114T140000Z" +
  `&location=${encodeURIComponent(`${fair.venue}, ${fair.address}`)}` +
  `&details=${encodeURIComponent("Free entry. Meet institutions from Canada and Germany and get professional career guidance. Bring your academic results and your passport.")}`;

const description = `Free education fair on ${fair.dateShort}, ${fair.time}, at ${fair.venue}, Borrowdale. Meet institutions, get professional career guidance and explore studying in Canada and Germany. Register now.`;

export const metadata: Metadata = {
  title: fair.name,
  description,
  alternates: { canonical: "/jan-fair-celebration/" },
  openGraph: { title: `${fair.name} | Nicho Tan Consulting`, description, url: "/jan-fair-celebration/", type: "website" },
};

const highlights = [
  { title: "Meet the institutions", text: "Speak to representatives from colleges and universities and ask them anything, face to face." },
  { title: "Professional career guidance", text: "Get honest advice on courses, careers and the pathway that fits your goals." },
  { title: "Canada and Germany", text: "Explore exciting study opportunities in two of the world's most popular study destinations." },
];

// Names must match the partner list in components/PartnerLogos.tsx.
const institutions = [
  "Trent University",
  "University of Manitoba",
  "Thompson Rivers University",
  "Kwantlen Polytechnic University",
  "Simon Fraser University",
  "Ontario Tech University",
  "University of Windsor",
  "University of Europe – Germany",
  "Saskatchewan Polytechnic",
  "Columbia College",
];

const photos = [
  { src: "/images/gallery/10.webp", alt: "A full hall of students and parents at a previous Nicho Tan education fair" },
  { src: "/images/home-3.webp", alt: "A presenter speaking to students at a previous Nicho Tan event" },
  { src: "/images/service-1.webp", alt: "A student holding university brochures from Canada" },
];

function Fact({ label, value, sub }: { label: string; value: string; sub?: string }) {
  return (
    <div className="rounded-2xl bg-white/10 p-5 ring-1 ring-white/20 backdrop-blur">
      <dt className="text-xs font-semibold uppercase tracking-widest text-leaf">{label}</dt>
      <dd className="mt-1.5 text-lg font-bold leading-snug text-white">{value}</dd>
      {sub && <dd className="mt-0.5 text-sm text-white/80">{sub}</dd>}
    </div>
  );
}

export default function Fair() {
  return (
    <>
      <section className="relative isolate overflow-hidden bg-ink text-white">
        <Image src="/images/hero-3.webp" alt="" fill sizes="100vw" priority className="-z-20 object-cover opacity-35" />
        <div aria-hidden className="absolute inset-0 -z-10 bg-gradient-to-b from-ink/60 via-ink/70 to-ink" />
        <div className="mx-auto max-w-6xl px-4 pb-16 pt-32 md:pb-24 md:pt-40">
          <p className="hero-rise text-sm font-semibold uppercase tracking-[0.25em] text-leaf">Nicho Tan Consulting invites you to the</p>
          <h1 className="hero-rise mt-3 max-w-3xl text-5xl font-extrabold leading-[1.05] tracking-tight md:text-7xl">
            2027 Study Abroad <span className="bg-gradient-to-r from-leaf to-white bg-clip-text text-transparent">Fair</span>
          </h1>
          <p className="hero-rise-late mt-5 max-w-2xl text-lg leading-relaxed text-white/90 md:text-xl">
            Your future has no borders. Come and find out how you can study in Canada or Germany, and take the first step towards your international education journey.
          </p>
          <dl className="hero-rise-late mt-10 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Fact label="Date" value={fair.dateLong} />
            <Fact label="Time" value={fair.time} />
            <Fact label="Venue" value={fair.venue} sub={fair.address} />
            <Fact label="Admission" value="Absolutely free" sub="Registration helps us plan" />
          </dl>
          <div className="hero-rise-late mt-10 flex flex-wrap items-center gap-4">
            <a
              href="#register"
              className="rounded-full bg-forest px-8 py-3.5 text-lg font-semibold text-on-forest shadow-lg transition hover:-translate-y-0.5 hover:brightness-110"
            >
              Register for free
            </a>
            <a
              href={calendarUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="rounded-full border border-white/50 px-7 py-3.5 font-semibold text-white transition hover:bg-white hover:text-ink"
            >
              Add to calendar<span className="sr-only"> (opens in a new tab)</span>
            </a>
          </div>
        </div>
      </section>

      <Section>
        <Heading center>What you can do at the fair</Heading>
        <ul className="grid gap-6 md:grid-cols-3">
          {highlights.map((h, i) => (
            <li key={h.title} className="rounded-2xl bg-surface p-7 shadow-lg ring-1 ring-line">
              <span aria-hidden className="flex h-11 w-11 items-center justify-center rounded-full bg-wash text-lg font-extrabold text-forest">
                {i + 1}
              </span>
              <h3 className="mt-4 text-xl font-bold text-ink">{h.title}</h3>
              <p className="mt-2 leading-relaxed text-muted">{h.text}</p>
            </li>
          ))}
        </ul>
      </Section>

      <Section tone="wash">
        <Heading center>Institutions you can meet</Heading>
        <PartnerLogos only={institutions} />
        <p className="mt-8 text-center">
          <span className="inline-flex items-center gap-3 rounded-full bg-forest px-7 py-3 text-lg font-bold text-on-forest shadow-lg">
            <span aria-hidden className="text-2xl leading-none">+</span>
            and many more institutions
          </span>
        </p>
      </Section>

      <Section>
        <div className="grid items-center gap-10 md:grid-cols-2">
          <div>
            <Heading>Come prepared</Heading>
            <p className="text-lg leading-relaxed text-muted">Come ready to explore opportunities, ask questions and take the first step. Please bring:</p>
            <ul className="mt-5 space-y-3 text-lg">
              {["Your academic results", "Your passport"].map((item) => (
                <li key={item} className="flex items-center gap-3 font-semibold text-ink">
                  <span aria-hidden className="flex h-7 w-7 items-center justify-center rounded-full bg-forest text-sm text-on-forest">
                    ✓
                  </span>
                  {item}
                </li>
              ))}
            </ul>
            <p className="mt-6 text-muted">Questions before the day? Write to us at <a className="underline" href="mailto:enquiries@nichotan.com">enquiries@nichotan.com</a>.</p>
          </div>
          <ul className="grid grid-cols-3 gap-3">
            {photos.map((p, i) => (
              <li key={p.src} className={`relative aspect-[3/4] overflow-hidden rounded-2xl shadow-lg ${i === 1 ? "mt-6" : ""}`}>
                <Image src={p.src} alt={p.alt} fill sizes="(min-width: 768px) 18vw, 30vw" className="object-cover" />
              </li>
            ))}
          </ul>
        </div>
      </Section>

      <Section className="scroll-mt-20" tone="white">
        <div id="register" className="scroll-mt-24">
          <Heading center>Register for the fair</Heading>
          <p className="mx-auto -mt-4 mb-8 max-w-2xl text-center text-lg text-muted">
            It takes a couple of minutes. Fill in the form below and we will see you on {fair.dateShort}.
          </p>
          <div className="mx-auto max-w-3xl rounded-2xl bg-surface p-2 shadow-xl ring-1 ring-line md:p-4">
            <LeadConnectorForm formId={fair.formId} name={fair.formName} height={fair.formHeight} />
          </div>
        </div>
      </Section>
    </>
  );
}
