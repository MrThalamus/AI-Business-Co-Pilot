import type { Metadata } from 'next';

export const metadata: Metadata = {
  title: 'Terms of Service | SalesPilot',
};

const LAST_UPDATED = 'August 28, 2026';
const CONTACT_EMAIL = 'saikot.workss@gmail.com';

export default function TermsOfServicePage() {
  return (
    <article>
      <h1 className="sp-display text-[30px] leading-tight font-semibold text-ink sm:text-[36px]">
        Terms of Service
      </h1>
      <p className="mt-2 text-[13px] text-ink/55">Last updated: {LAST_UPDATED}</p>

      <p className="mt-8 text-[15px] leading-relaxed text-ink/75">
        These terms cover your use of SalesPilot. By registering an account or connecting a
        Facebook Page, you agree to them.
      </p>

      <Section title="What SalesPilot is">
        <p>
          SalesPilot is an AI operations co-pilot for small online sellers: it drafts replies to
          your Page&rsquo;s comments and messages, negotiates price within bounds you set, turns
          product photos into marketing posts, and surfaces basic growth analytics — all with your
          review and approval built into every action that publishes, sends, or agrees to a price
          on your behalf, except the narrow set of routine reply categories you can explicitly
          opt in to auto-sending.
        </p>
        <p>
          SalesPilot is under active development. Some features described on this site may still
          be rolling out, and we&rsquo;ll do our best to flag anything that isn&rsquo;t ready yet
          rather than let it fail quietly.
        </p>
      </Section>

      <Section title="Your account and your Page">
        <p>
          You need to be the owner or an authorized administrator of any Facebook Page you connect
          — SalesPilot only acts on Pages you&rsquo;ve given it permission to manage, and only
          within the scopes that connection grants. You&rsquo;re responsible for keeping your
          login credentials confidential and for what happens under your account.
        </p>
      </Section>

      <Section title="Your responsibilities">
        <p>
          You&rsquo;re responsible for the accuracy of what you configure — product prices, the
          price floor and discount limits for negotiation, and the content you approve for
          publishing. SalesPilot enforces the floor you set mechanically; it does not decide what
          that floor should be.
        </p>
        <p>
          AI-drafted replies, captions, and negotiated prices are suggestions until you (or an
          auto-reply setting you turned on) approve them — review what you approve before it goes
          out, particularly anything the AI drafted from an ambiguous or low-confidence message.
        </p>
        <p>
          You agree not to use SalesPilot to send spam, to negotiate or publish anything that
          violates Meta&rsquo;s own policies for Pages and Messenger, or to connect a Page you
          don&rsquo;t have authority over.
        </p>
      </Section>

      <Section title="Service availability">
        <p>
          SalesPilot is provided &ldquo;as is,&rdquo; without warranty of any kind. We rely on
          third-party services — Meta&rsquo;s Graph API, Google&rsquo;s Gemini API, remove.bg, and
          our hosting providers — and an outage or change on their end can affect SalesPilot in
          ways outside our control. We&rsquo;ll fix what we can, as fast as we reasonably can.
        </p>
      </Section>

      <Section title="Limitation of liability">
        <p>
          To the fullest extent the law allows, SalesPilot and its operator are not liable for
          indirect, incidental, or consequential damages arising from your use of the service —
          including a missed message, a negotiation outcome, or a publishing error — beyond
          correcting the underlying issue.
        </p>
      </Section>

      <Section title="Ending your account">
        <p>
          You can disconnect your Facebook Page or stop using SalesPilot at any time. We may
          suspend or terminate an account that violates these terms, misuses the service, or
          violates Meta&rsquo;s platform policies in a way that puts other users or the connection
          itself at risk.
        </p>
      </Section>

      <Section title="Changes to these terms">
        <p>
          If these terms change, we&rsquo;ll update the date at the top of this page. Continuing
          to use SalesPilot after a change means you accept the update.
        </p>
      </Section>

      <Section title="Contact">
        <p>
          Questions about these terms:{' '}
          <a href={`mailto:${CONTACT_EMAIL}`} className="text-primary underline underline-offset-2">
            {CONTACT_EMAIL}
          </a>
          .
        </p>
      </Section>
    </article>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="mt-9">
      <h2 className="sp-display text-[19px] font-semibold text-ink">{title}</h2>
      <div className="mt-2.5 space-y-3 text-[14.5px] leading-relaxed text-ink/75">{children}</div>
    </section>
  );
}
