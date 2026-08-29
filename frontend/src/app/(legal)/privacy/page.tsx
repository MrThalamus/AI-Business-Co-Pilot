import type { Metadata } from 'next';

export const metadata: Metadata = {
  title: 'Privacy Policy | SalesPilot',
};

const LAST_UPDATED = 'August 28, 2026';
const CONTACT_EMAIL = 'saikot.workss@gmail.com';

export default function PrivacyPolicyPage() {
  return (
    <article>
      <h1 className="sp-display text-[30px] leading-tight font-semibold text-ink sm:text-[36px]">
        Privacy Policy
      </h1>
      <p className="mt-2 text-[13px] text-ink/55">Last updated: {LAST_UPDATED}</p>

      <p className="mt-8 text-[15px] leading-relaxed text-ink/75">
        SalesPilot (&ldquo;SalesPilot,&rdquo; &ldquo;we,&rdquo; &ldquo;us&rdquo;) is an AI
        operations co-pilot for small online sellers, connecting to your Facebook Page (and, as
        those channels launch, Instagram and WhatsApp) to help you handle comments, direct
        messages, price negotiation, product marketing, and restock notifications. This policy
        explains what data we collect through that connection, why, and how you can control it.
      </p>

      <Section title="What we collect">
        <p>
          <strong className="font-semibold text-ink">Your account.</strong> The name, email,
          and optional phone number you register with, and your password (stored only as a
          salted hash — we never see or store it in plain text).
        </p>
        <p>
          <strong className="font-semibold text-ink">Your connected Page.</strong> When you
          connect a Facebook Page, we store the Page&rsquo;s id, name, and the access token Meta
          issues for it. The token is encrypted before it ever reaches our database and is used
          only to act on your behalf on that Page — reading comments and messages, and publishing
          the replies, posts, and notifications you or SalesPilot&rsquo;s AI approve.
        </p>
        <p>
          <strong className="font-semibold text-ink">Conversations with your customers.</strong>{' '}
          Messages sent to your Page&rsquo;s inbox, and comments on your Page&rsquo;s posts —
          including the sender&rsquo;s name and profile id where Meta provides it — so they can
          appear in your dashboard and be used to draft AI-suggested replies.
        </p>
        <p>
          <strong className="font-semibold text-ink">Your products and negotiations.</strong>{' '}
          Product listings, prices, stock levels, and the record of any price-negotiation
          conversation your customers have with SalesPilot&rsquo;s AI on your behalf, including
          the floor and discount bounds you set.
        </p>
        <p>
          <strong className="font-semibold text-ink">Photos and posts.</strong> Product photos
          you upload for marketing, the refined images and captions generated from them, and your
          approval or rejection of each one before it publishes.
        </p>
        <p>
          <strong className="font-semibold text-ink">Style calibration.</strong> Sample answers
          you give us so the AI&rsquo;s captions, drafts, and replies sound like you rather than a
          generic assistant.
        </p>
      </Section>

      <Section title="How we use it">
        <p>
          Everything above exists to run the product: showing your comments and messages in one
          inbox, drafting AI replies and captions in your voice, enforcing the price floor you set
          during negotiation, and surfacing simple analytics (inquiry-to-sale ratios, stale stock,
          comment and message volume) computed from your own data — no AI model or forecast
          involved in the analytics themselves.
        </p>
        <p>
          We only send a model the minimum context needed for the task at hand (a single
          conversation, a single product), never your full message history, and every AI-drafted
          reply, post, or negotiated price waits for your approval before anything is sent or
          published, except the narrow set of routine, low-risk reply categories you can
          explicitly opt in to auto-sending.
        </p>
      </Section>

      <Section title="Who we share it with">
        <p>To do any of the above, parts of your data pass through:</p>
        <ul className="mt-2 list-disc space-y-1.5 pl-5">
          <li>
            <strong className="font-semibold text-ink">Meta Platforms, Inc.</strong> — the
            Facebook/Instagram Graph API, to receive comments and messages and to publish what you
            approve.
          </li>
          <li>
            <strong className="font-semibold text-ink">Google (Gemini API)</strong> — to draft
            captions, replies, and negotiation phrasing, and to classify comments and messages.
          </li>
          <li>
            <strong className="font-semibold text-ink">remove.bg</strong> — to remove backgrounds
            from product photos you submit for a marketing post.
          </li>
          <li>
            <strong className="font-semibold text-ink">Supabase and Railway</strong> — our
            database and application hosting.
          </li>
          <li>
            <strong className="font-semibold text-ink">Vercel</strong> — hosting for this website.
          </li>
        </ul>
        <p className="mt-3">
          We do not sell your data or your customers&rsquo; data, and we do not use it for
          advertising.
        </p>
      </Section>

      <Section title="Data from Meta">
        <p>
          Data we receive through Facebook or Instagram (&ldquo;Platform Data&rdquo;) is used only
          to provide the SalesPilot features you&rsquo;ve connected — it is not used for any
          purpose Meta&rsquo;s Platform Terms don&rsquo;t permit, and we retain it only for as
          long as it&rsquo;s needed to provide the service or as Meta&rsquo;s policies require.
          Disconnecting your Page (below) stops new Platform Data from being collected.
        </p>
      </Section>

      <Section title="Security">
        <p>
          Page access tokens are encrypted at rest and never sent to your browser. Passwords are
          hashed, never stored or logged in plain text. Every request to our API is authenticated,
          and every database query is scoped so one seller&rsquo;s data is never visible to
          another&rsquo;s. Incoming Facebook webhook events are signature-verified before we
          process them.
        </p>
      </Section>

      <Section title="Your choices">
        <p>
          You can disconnect your Facebook Page at any time from Settings — this deletes the
          stored access token immediately and stops new messages or comments from being received.
        </p>
        <p>
          To request a copy of your data, or deletion of your account and everything tied to it,
          email{' '}
          <a href={`mailto:${CONTACT_EMAIL}`} className="text-primary underline underline-offset-2">
            {CONTACT_EMAIL}
          </a>
          . We&rsquo;ll confirm and complete deletion requests within 30 days.
        </p>
      </Section>

      <Section title="Children">
        <p>
          SalesPilot is a business tool for sellers, not directed at children, and we do not
          knowingly collect data from anyone under 16.
        </p>
      </Section>

      <Section title="Changes to this policy">
        <p>
          If this policy changes, we&rsquo;ll update the date at the top of this page. Continuing
          to use SalesPilot after a change means you accept the update.
        </p>
      </Section>

      <Section title="Contact">
        <p>
          Questions about this policy or your data:{' '}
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
