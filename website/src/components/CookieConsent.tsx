"use client";

import Link from "next/link";
import Script from "next/script";
import { useSyncExternalStore } from "react";
import { site } from "@/content/site";

type Choice = "accepted" | "declined" | null;

const KEY = "nt-cookie-consent";
const CHANGED = "nt-cookie-consent-changed";

// Used when the browser blocks storage: the choice then lasts until the page is closed.
let memory: Choice = null;

function read(): Choice {
  try {
    const v = window.localStorage.getItem(KEY);
    return v === "accepted" || v === "declined" ? v : null;
  } catch {
    return memory;
  }
}

function write(choice: Choice) {
  memory = choice;
  try {
    if (choice) window.localStorage.setItem(KEY, choice);
    else window.localStorage.removeItem(KEY);
  } catch {
    // Storage is blocked; `memory` holds the choice.
  }
  window.dispatchEvent(new Event(CHANGED));
}

function subscribe(onChange: () => void) {
  window.addEventListener(CHANGED, onChange);
  window.addEventListener("storage", onChange); // another tab changed it
  return () => {
    window.removeEventListener(CHANGED, onChange);
    window.removeEventListener("storage", onChange);
  };
}

/** Removes the Google Analytics cookies left from an earlier "Accept". */
function clearAnalyticsCookies() {
  const parts = window.location.hostname.split(".");
  const domains = ["", ...parts.map((_, i) => `; domain=.${parts.slice(i).join(".")}`)];
  for (const cookie of document.cookie.split(";")) {
    const name = cookie.split("=")[0].trim();
    if (!name.startsWith("_ga")) continue;
    for (const domain of domains) document.cookie = `${name}=; max-age=0; path=/${domain}`;
  }
}

/**
 * Google Analytics and the chat widget set cookies, so neither is loaded until the visitor accepts.
 * Until they choose, a banner asks; the footer's "Cookie settings" brings it back.
 */
export default function CookieConsent() {
  // `undefined` on the server, so the static page contains neither the banner nor the scripts.
  const choice = useSyncExternalStore<Choice | undefined>(subscribe, read, () => undefined);

  if (choice === "accepted") {
    return (
      <>
        <Script src={`https://www.googletagmanager.com/gtag/js?id=${site.googleTag}`} strategy="afterInteractive" />
        <Script id="gtag" strategy="afterInteractive">
          {`window.dataLayer=window.dataLayer||[];function gtag(){dataLayer.push(arguments);}gtag('js',new Date());gtag('config','${site.googleTag}');`}
        </Script>
        <Script
          src="https://widgets.leadconnectorhq.com/loader.js"
          data-resources-url="https://widgets.leadconnectorhq.com/chat-widget/loader.js"
          data-widget-id={site.chatWidgetId}
          strategy="lazyOnload"
        />
      </>
    );
  }

  if (choice !== null) return null;

  const button = "flex-1 rounded-md px-5 py-2.5 text-sm font-semibold sm:flex-none";
  return (
    <section aria-label="Cookie consent" className="fixed inset-x-3 bottom-3 z-50 mx-auto max-w-3xl rounded-2xl border border-line bg-surface p-5 text-ink shadow-2xl sm:flex sm:items-center sm:gap-6">
      <p className="text-sm leading-relaxed">
        We use cookies to measure visits and to run our chat window. They are only set if you accept.{" "}
        <Link href="/cookie-policy/" className="font-semibold underline">Cookie Policy</Link>
      </p>
      <div className="mt-4 flex shrink-0 gap-3 sm:mt-0">
        <button type="button" onClick={() => write("declined")} className={`${button} border border-forest text-forest hover:bg-wash`}>
          Decline
        </button>
        <button type="button" onClick={() => write("accepted")} className={`${button} bg-forest text-on-forest hover:brightness-110`}>
          Accept
        </button>
      </div>
    </section>
  );
}

export function CookieSettingsButton() {
  function reopen() {
    const wasAccepted = read() === "accepted";
    write(null);
    // Scripts that already ran can't be unloaded, so start the page afresh without them.
    if (wasAccepted) {
      clearAnalyticsCookies();
      window.location.reload();
    }
  }

  return (
    <button type="button" onClick={reopen} className="underline transition hover:text-leaf">
      Cookie settings
    </button>
  );
}
