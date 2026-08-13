"use client";

import {
  AlertTriangle,
  Check,
  CheckCircle2,
  ChevronRight,
  Filter,
  MessageCircle,
  MoreHorizontal,
  Search,
  ShieldAlert,
  Sparkles,
  UserRound,
  X,
} from "lucide-react";
import { useMemo, useState } from "react";

type CommentType = "Routine" | "Product" | "Risk";
type Status = "AI replied" | "Needs you" | "Pending approval";

type CommentItem = {
  id: number;
  customer: string;
  initials: string;
  platform: "Facebook" | "Instagram";
  product: string;
  comment: string;
  time: string;
  type: CommentType;
  status: Status;
  sentiment: "Positive" | "Neutral" | "Negative";
  suggestedReply: string;
  reason?: string;
};

const comments: CommentItem[] = [
  {
    id: 1,
    customer: "Rahim Ahmed",
    initials: "RA",
    platform: "Facebook",
    product: "Premium Panjabi",
    comment: "Price koto bhai?",
    time: "3 min ago",
    type: "Routine",
    status: "AI replied",
    sentiment: "Neutral",
    suggestedReply:
      "Ji, Premium Panjabi er price ৳1,500. Dhakar moddhe delivery available.",
  },
  {
    id: 2,
    customer: "Nadia Sultana",
    initials: "NS",
    platform: "Instagram",
    product: "Linen Kurta",
    comment: "Size ta exchange kora jabe?",
    time: "7 min ago",
    type: "Risk",
    status: "Needs you",
    sentiment: "Negative",
    suggestedReply:
      "Ji, size exchange er option ache. Apnar order number ta dile ami check kore dite parbo.",
    reason:
      "The comment involves an exchange request. The AI should not make a commitment about the seller's return policy without owner confirmation.",
  },
  {
    id: 3,
    customer: "Karim Hasan",
    initials: "KH",
    platform: "Facebook",
    product: "Classic Oxford Shirt",
    comment: "M size available?",
    time: "12 min ago",
    type: "Product",
    status: "AI replied",
    sentiment: "Neutral",
    suggestedReply:
      "Ji, M size currently available ache. Price ৳1,800.",
  },
  {
    id: 4,
    customer: "Sadia Rahman",
    initials: "SR",
    platform: "Instagram",
    product: "Embroidered Polo",
    comment: "Abar stock e kobe ashbe?",
    time: "18 min ago",
    type: "Routine",
    status: "AI replied",
    sentiment: "Neutral",
    suggestedReply:
      "Ekhon stock out. Restock hole amra janate parbo.",
  },
  {
    id: 5,
    customer: "Tanvir Chowdhury",
    initials: "TC",
    platform: "Facebook",
    product: "Premium Panjabi",
    comment: "Product ta damaged chilo. Ei business er service ekdom kharap.",
    time: "24 min ago",
    type: "Risk",
    status: "Pending approval",
    sentiment: "Negative",
    suggestedReply:
      "We're sorry about the issue. Please send us your order number and a photo of the product so we can review the case.",
    reason:
      "The comment is a public complaint. The AI has prepared a response but will not publish it without owner approval.",
  },
  {
    id: 6,
    customer: "Fahim Kabir",
    initials: "FK",
    platform: "Instagram",
    product: "Classic Oxford Shirt",
    comment: "Delivery charge koto?",
    time: "31 min ago",
    type: "Routine",
    status: "AI replied",
    sentiment: "Positive",
    suggestedReply:
      "Dhakar moddhe delivery charge ৳70. Dhakar baire courier charge applicable.",
  },
];

export default function CommentsPage() {
  const [activeId, setActiveId] = useState(1);
  const [filter, setFilter] = useState<
    "All" | "Routine" | "Product" | "Risk"
  >("All");
  const [query, setQuery] = useState("");
  const [approved, setApproved] = useState<number[]>([]);
  const [dismissed, setDismissed] = useState<number[]>([]);
  const [editing, setEditing] = useState(false);
  const [reply, setReply] = useState("");

  const visibleComments = useMemo(() => {
    return comments.filter((item) => {
      if (dismissed.includes(item.id)) return false;

      const filterMatch =
        filter === "All" || item.type === filter;

      const searchMatch =
        !query ||
        item.customer
          .toLowerCase()
          .includes(query.toLowerCase()) ||
        item.comment
          .toLowerCase()
          .includes(query.toLowerCase()) ||
        item.product
          .toLowerCase()
          .includes(query.toLowerCase());

      return filterMatch && searchMatch;
    });
  }, [filter, query, dismissed]);

  const active =
    comments.find((item) => item.id === activeId) ??
    comments[0];

  const isApproved = approved.includes(active.id);

  function selectComment(item: CommentItem) {
    setActiveId(item.id);
    setReply(item.suggestedReply);
    setEditing(false);
  }

  function approveReply() {
    setApproved((items) =>
      items.includes(active.id)
        ? items
        : [...items, active.id]
    );
  }

  function dismissComment() {
    setDismissed((items) =>
      items.includes(active.id)
        ? items
        : [...items, active.id]
    );

    const next = comments.find(
      (item) =>
        item.id !== active.id &&
        !dismissed.includes(item.id)
    );

    if (next) {
      setActiveId(next.id);
      setReply(next.suggestedReply);
    }
  }

  return (
    <div className="space-y-5">

      {/* =========================================================
          HEADER
      ========================================================= */}

      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-5">

        <div className="flex flex-col gap-4 lg:flex-row lg:items-center lg:justify-between">

          <div>
            <div className="flex items-center gap-2">
              <div className="grid h-9 w-9 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">
                <MessageCircle size={17} />
              </div>

              <div>
                <h2 className="text-sm font-bold text-[#1d2232]">
                  Comments
                </h2>

                <p className="mt-0.5 text-[10px] text-[#8a92a4]">
                  AI classifies comments and escalates risky conversations.
                </p>
              </div>
            </div>
          </div>

          <div className="flex items-center gap-2">

            <div className="rounded-xl bg-[#edf8f2] px-3 py-2">
              <p className="text-[9px] text-[#6e788b]">
                AI handled today
              </p>

              <p className="mt-0.5 text-sm font-bold text-[#1b9b61]">
                38
              </p>
            </div>

            <div className="rounded-xl bg-[#fff0ef] px-3 py-2">
              <p className="text-[9px] text-[#6e788b]">
                Need you
              </p>

              <p className="mt-0.5 text-sm font-bold text-[#d65353]">
                3
              </p>
            </div>

          </div>
        </div>
      </section>

      {/* =========================================================
          FILTER BAR
      ========================================================= */}

      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-4">

        <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">

          <div className="flex gap-1.5 overflow-x-auto">

            {(
              ["All", "Routine", "Product", "Risk"] as const
            ).map((item) => (
              <button
                key={item}
                onClick={() => setFilter(item)}
                className={`whitespace-nowrap rounded-lg px-3 py-2 text-[10px] font-bold transition ${
                  filter === item
                    ? "bg-[#5b5ce2] text-white"
                    : "bg-[#f7f8fa] text-[#737c8f] hover:bg-[#eef0f5]"
                }`}
              >
                {item}
              </button>
            ))}

          </div>

          <div className="flex items-center gap-2">

            <div className="flex h-9 w-full items-center gap-2 rounded-xl border border-[#e2e5eb] bg-[#fafbfc] px-3 sm:w-[240px]">
              <Search
                size={14}
                className="text-[#9aa1b0]"
              />

              <input
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Search comments..."
                className="w-full bg-transparent text-[10px] outline-none placeholder:text-[#a0a7b6]"
              />
            </div>

            <button className="grid h-9 w-9 shrink-0 place-items-center rounded-xl border border-[#e2e5eb] text-[#7d8698] hover:bg-[#f7f8fa]">
              <Filter size={14} />
            </button>

          </div>
        </div>
      </section>

      {/* =========================================================
          MAIN COMMENTS WORKSPACE
      ========================================================= */}

      <section className="grid min-h-[620px] overflow-hidden rounded-2xl border border-[#e6e8f0] bg-white lg:grid-cols-[360px_1fr]">

        {/* =======================================================
            COMMENT LIST
        ======================================================= */}

        <div className="border-b border-[#e8eaf0] lg:border-b-0 lg:border-r">

          <div className="flex items-center justify-between border-b border-[#eef0f4] px-4 py-3">

            <div>
              <p className="text-xs font-bold text-[#272c3c]">
                Incoming comments
              </p>

              <p className="mt-0.5 text-[9px] text-[#969eae]">
                {visibleComments.length} visible
              </p>
            </div>

            <button className="rounded-lg p-2 text-[#858da0] hover:bg-[#f5f6f9]">
              <MoreHorizontal size={16} />
            </button>

          </div>

          <div className="max-h-[620px] overflow-y-auto">

            {visibleComments.length === 0 ? (
              <div className="p-8 text-center">
                <CheckCircle2
                  size={25}
                  className="mx-auto text-[#1b9b61]"
                />

                <p className="mt-3 text-xs font-bold text-[#303649]">
                  No comments found
                </p>

                <p className="mt-1 text-[10px] text-[#939bab]">
                  Try another filter or search term.
                </p>
              </div>
            ) : (
              visibleComments.map((item) => (
                <button
                  key={item.id}
                  onClick={() => selectComment(item)}
                  className={`w-full border-b border-[#eef0f4] px-4 py-4 text-left transition ${
                    active.id === item.id
                      ? "bg-[#fafaff] shadow-[inset_3px_0_#5b5ce2]"
                      : "hover:bg-[#fafbfc]"
                  }`}
                >

                  <div className="flex gap-3">

                    <Avatar initials={item.initials} />

                    <div className="min-w-0 flex-1">

                      <div className="flex items-center justify-between gap-2">

                        <p className="truncate text-xs font-bold text-[#272c3c]">
                          {item.customer}
                        </p>

                        <span className="shrink-0 text-[9px] text-[#a0a7b5]">
                          {item.time}
                        </span>

                      </div>

                      <p className="mt-1 text-[9px] text-[#969eae]">
                        {item.product}
                      </p>

                      <p className="mt-2 line-clamp-2 text-[10px] leading-4 text-[#626b7d]">
                        {item.comment}
                      </p>

                      <div className="mt-3 flex items-center justify-between">

                        <Classification type={item.type} />

                        <Status status={item.status} />

                      </div>

                    </div>

                  </div>
                </button>
              ))
            )}

          </div>
        </div>

        {/* =======================================================
            COMMENT DETAIL
        ======================================================= */}

        <div className="flex min-w-0 flex-col">

          {/* Detail header */}
          <div className="flex items-center gap-3 border-b border-[#e8eaf0] px-5 py-4">

            <Avatar initials={active.initials} />

            <div className="min-w-0 flex-1">

              <div className="flex items-center gap-2">

                <h3 className="truncate text-sm font-bold text-[#252a3a]">
                  {active.customer}
                </h3>

                <span className="rounded-full bg-[#f0f0ff] px-2 py-0.5 text-[8px] font-bold text-[#5557d9]">
                  {active.platform}
                </span>

              </div>

              <p className="mt-1 text-[9px] text-[#929aaa]">
                Commented on {active.product}
              </p>

            </div>

            <button className="rounded-lg p-2 text-[#858da0] hover:bg-[#f5f6f9]">
              <MoreHorizontal size={17} />
            </button>

          </div>

          {/* Detail content */}
          <div className="flex-1 overflow-y-auto bg-[#f8f9fb] p-5">

            <div className="mx-auto max-w-2xl space-y-5">

              {/* Original comment */}
              <div>

                <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                  Customer comment
                </p>

                <div className="rounded-2xl rounded-tl-md bg-white p-4 shadow-sm">

                  <div className="flex gap-3">

                    <Avatar initials={active.initials} />

                    <div className="min-w-0 flex-1">

                      <div className="flex items-center justify-between">

                        <p className="text-[10px] font-bold text-[#303649]">
                          {active.customer}
                        </p>

                        <span className="text-[9px] text-[#a0a7b5]">
                          {active.time}
                        </span>

                      </div>

                      <p className="mt-3 text-xs leading-6 text-[#4f586b]">
                        {active.comment}
                      </p>

                    </div>
                  </div>

                </div>
              </div>

              {/* Classification */}
              <div className="rounded-2xl border border-[#e4e6ed] bg-white p-4">

                <div className="flex items-center justify-between">

                  <div className="flex items-center gap-2">

                    <div className="grid h-8 w-8 place-items-center rounded-lg bg-[#f0f0ff] text-[#5557d9]">
                      <Sparkles size={14} />
                    </div>

                    <div>
                      <p className="text-[10px] font-bold text-[#303649]">
                        AI classification
                      </p>

                      <p className="text-[9px] text-[#969eae]">
                        Automatically analyzed
                      </p>
                    </div>

                  </div>

                  <Classification type={active.type} />

                </div>

                <div className="mt-4 grid gap-3 sm:grid-cols-2">

                  <ClassificationMetric
                    label="Intent"
                    value={active.type === "Routine" ? "Information request" : active.type === "Product" ? "Product inquiry" : "Potential issue"}
                  />

                  <ClassificationMetric
                    label="Sentiment"
                    value={active.sentiment}
                  />

                </div>

              </div>

              {/* Risk explanation */}
              {active.type === "Risk" && (
                <div className="rounded-2xl border border-[#f1d6d3] bg-[#fff8f7] p-4">

                  <div className="flex gap-3">

                    <div className="grid h-8 w-8 shrink-0 place-items-center rounded-lg bg-[#fff0ef] text-[#d65353]">
                      <ShieldAlert size={15} />
                    </div>

                    <div>

                      <p className="text-[10px] font-bold text-[#4a302e]">
                        Auto-reply blocked
                      </p>

                      <p className="mt-1 text-[10px] leading-5 text-[#806967]">
                        {active.reason}
                      </p>

                    </div>

                  </div>

                </div>
              )}

              {/* Suggested response */}
              <div className="rounded-2xl border border-[#dddffb] bg-white p-4 shadow-sm">

                <div className="flex items-center justify-between">

                  <div className="flex items-center gap-2">

                    <div className="grid h-8 w-8 place-items-center rounded-lg bg-[#f0f0ff] text-[#5557d9]">
                      <Sparkles size={14} />
                    </div>

                    <div>
                      <p className="text-[10px] font-bold text-[#303649]">
                        AI suggested reply
                      </p>

                      <p className="text-[9px] text-[#969eae]">
                        Matches your configured seller tone
                      </p>
                    </div>

                  </div>

                  {!editing && (
                    <button
                      onClick={() => setEditing(true)}
                      className="text-[9px] font-bold text-[#5557d9] hover:underline"
                    >
                      Edit
                    </button>
                  )}

                </div>

                {editing ? (
                  <textarea
                    value={reply}
                    onChange={(e) => setReply(e.target.value)}
                    rows={4}
                    className="mt-4 w-full resize-none rounded-xl border border-[#dfe2e9] bg-[#fafbfc] p-3 text-[11px] leading-5 text-[#4f586b] outline-none focus:border-[#bfc1f1]"
                  />
                ) : (
                  <div className="mt-4 rounded-xl bg-[#f8f8ff] p-4">
                    <p className="text-[11px] leading-5 text-[#4f586b]">
                      “{reply || active.suggestedReply}”
                    </p>
                  </div>
                )}

                <div className="mt-4 flex flex-wrap gap-2">

                  {active.type === "Risk" ? (
                    <>
                      <button
                        onClick={approveReply}
                        disabled={isApproved}
                        className={`inline-flex items-center gap-2 rounded-lg px-4 py-2 text-[10px] font-bold text-white ${
                          isApproved
                            ? "bg-[#1b9b61]"
                            : "bg-[#5b5ce2] hover:bg-[#4f51d8]"
                        }`}
                      >
                        {isApproved ? (
                          <>
                            <Check size={13} />
                            Approved
                          </>
                        ) : (
                          <>
                            <Check size={13} />
                            Approve & reply
                          </>
                        )}
                      </button>

                      <button
                        onClick={dismissComment}
                        className="inline-flex items-center gap-2 rounded-lg border border-[#e1e4eb] bg-white px-4 py-2 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa]"
                      >
                        <X size={13} />
                        Dismiss
                      </button>
                    </>
                  ) : (
                    <button
                      onClick={approveReply}
                      disabled={isApproved}
                      className={`inline-flex items-center gap-2 rounded-lg px-4 py-2 text-[10px] font-bold ${
                        isApproved
                          ? "bg-[#edf8f2] text-[#1b9b61]"
                          : "bg-[#5b5ce2] text-white hover:bg-[#4f51d8]"
                      }`}
                    >
                      {isApproved ? (
                        <>
                          <CheckCircle2 size={13} />
                          Reply sent
                        </>
                      ) : (
                        <>
                          <Check size={13} />
                          Use reply
                        </>
                      )}
                    </button>
                  )}

                  <button
                    onClick={() => setReply(active.suggestedReply)}
                    className="rounded-lg border border-[#e1e4eb] bg-white px-4 py-2 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa]"
                  >
                    Regenerate
                  </button>

                </div>

              </div>

            </div>
          </div>

          {/* Bottom status */}
          <div className="border-t border-[#e7e9ef] bg-white px-5 py-3">

            <div className="flex items-center justify-between">

              <div className="flex items-center gap-2">

                <div className="h-1.5 w-1.5 rounded-full bg-[#1b9b61]" />

                <span className="text-[9px] text-[#858da0]">
                  AI moderation is active
                </span>

              </div>

              <span className="text-[9px] text-[#a0a7b5]">
                Owner approval required for risky replies
              </span>

            </div>

          </div>

        </div>
      </section>

      {/* =========================================================
          FOOTER INSIGHT
      ========================================================= */}

      <section className="rounded-2xl border border-[#dddffb] bg-[#fafaff] p-4">

        <div className="flex items-start gap-3">

          <div className="grid h-9 w-9 shrink-0 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">
            <Sparkles size={16} />
          </div>

          <div>

            <p className="text-[10px] font-bold text-[#363b50]">
              Copilot insight
            </p>

            <p className="mt-1 text-[10px] leading-5 text-[#747d91]">
              Most comments today are routine product questions.
              The Copilot is handling those automatically while
              complaints and policy-sensitive requests are being
              escalated for owner review.
            </p>

          </div>

        </div>

      </section>

    </div>
  );
}

/* ===============================================================
   AVATAR
================================================================ */

function Avatar({
  initials,
}: {
  initials: string;
}) {
  return (
    <div className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[#e9eaff] text-[10px] font-bold text-[#5557d9]">
      {initials}
    </div>
  );
}

/* ===============================================================
   CLASSIFICATION
================================================================ */

function Classification({
  type,
}: {
  type: CommentType;
}) {
  const config = {
    Routine: {
      label: "Routine",
      className: "bg-[#edf8f2] text-[#1b9b61]",
    },
    Product: {
      label: "Product",
      className: "bg-[#f0f0ff] text-[#5557d9]",
    },
    Risk: {
      label: "Risk",
      className: "bg-[#fff0ef] text-[#d65353]",
    },
  };

  const item = config[type];

  return (
    <span
      className={`rounded-full px-2.5 py-1 text-[8px] font-bold ${item.className}`}
    >
      {item.label}
    </span>
  );
}

/* ===============================================================
   STATUS
================================================================ */

function Status({
  status,
}: {
  status: Status;
}) {
  const config = {
    "AI replied": "bg-[#edf8f2] text-[#1b9b61]",
    "Needs you": "bg-[#fff0ef] text-[#d65353]",
    "Pending approval": "bg-[#fff7e8] text-[#b97809]",
  };

  return (
    <span
      className={`rounded-full px-2 py-0.5 text-[8px] font-bold ${config[status]}`}
    >
      {status}
    </span>
  );
}

/* ===============================================================
   CLASSIFICATION METRIC
================================================================ */

function ClassificationMetric({
  label,
  value,
}: {
  label: string;
  value: string;
}) {
  return (
    <div className="rounded-xl bg-[#f8f9fb] p-3">
      <p className="text-[9px] text-[#929aaa]">
        {label}
      </p>

      <p className="mt-1 text-[10px] font-bold text-[#444b5e]">
        {value}
      </p>
    </div>
  );
}