import type { Metadata } from "next";
import { EventsList } from "@/components/Events";
import PageHero from "@/components/PageHero";
import Section from "@/components/Section";

export const metadata: Metadata = {
  title: "Events",
  description: "Education expos and other events held by Nicho Tan Consulting.",
  alternates: { canonical: "/events/" },
};

export default function Events() {
  return (
    <>
      <PageHero title="Events" />
      <Section>
        <EventsList />
      </Section>
    </>
  );
}
