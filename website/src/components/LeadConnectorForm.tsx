import Link from "next/link";
import Script from "next/script";

/** The university event registration forms are hosted by LeadConnector (GoHighLevel); the old pages embedded them exactly like this. */
export default function LeadConnectorForm({ formId, name, height }: { formId: string; name: string; height: number }) {
  return (
    <>
      <p className="mb-3 text-sm text-muted">
        By registering you accept our <Link href="/terms-and-conditions/" target="_blank" className="font-medium underline">Terms and Conditions</Link> and
        consent to us using your details as described in our <Link href="/privacy-policy/" target="_blank" className="font-medium underline">Privacy Policy</Link>.
      </p>
      <iframe
        src={`https://api.leadconnectorhq.com/widget/form/${formId}`}
        title={name}
        data-layout="{'id':'INLINE'}"
        data-trigger-type="alwaysShow"
        data-activation-type="alwaysActivated"
        data-deactivation-type="neverDeactivate"
        data-form-name={name}
        data-height={height}
        data-layout-iframe-id={`inline-${formId}`}
        data-form-id={formId}
        id={`inline-${formId}`}
        style={{ width: "100%", height: `${height}px`, border: "none", borderRadius: "3px" }}
      />
      <Script src="https://link.msgsndr.com/js/form_embed.js" strategy="lazyOnload" />
    </>
  );
}
