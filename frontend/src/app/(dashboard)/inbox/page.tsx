"use client";

import {
  AlertTriangle,
  ArrowLeft,
  Bot,
  CheckCheck,
  MessageCircle,
  MoreHorizontal,
  Paperclip,
  Phone,
  Search,
  Send,
  Sparkles,
  UserRound,
} from "lucide-react";
import { useMemo, useState } from "react";

type Channel = "Messenger" | "Instagram" | "WhatsApp";
type ConversationStatus = "AI handling" | "Needs you";

type Conversation = {
  id: number;
  name: string;
  initials: string;
  channel: Channel;
  status: ConversationStatus;
  unread: number;
  lastMessage: string;
  time: string;
  product: string;
  productPrice: string;
  tag: string;
  messages: {
    sender: "customer" | "ai" | "owner";
    text: string;
    time: string;
  }[];
};

const conversations: Conversation[] = [
  {
    id: 1,
    name: "Rahim Ahmed",
    initials: "RA",
    channel: "Messenger",
    status: "AI handling",
    unread: 2,
    lastMessage: "1300 korle ekhon-i nibo.",
    time: "2m",
    product: "Premium Panjabi",
    productPrice: "৳1,500",
    tag: "Negotiation",
    messages: [
      {
        sender: "customer",
        text: "Bhai, Premium Panjabi ta available?",
        time: "10:41 AM",
      },
      {
        sender: "ai",
        text: "Ji, available ache. Price ৳1,500. Dhakar moddhe delivery available.",
        time: "10:42 AM",
      },
      {
        sender: "customer",
        text: "Last price koto?",
        time: "10:43 AM",
      },
      {
        sender: "ai",
        text: "Apu/Bhai, ৳1,350 e dite parbo.",
        time: "10:43 AM",
      },
      {
        sender: "customer",
        text: "1300 korle ekhon-i nibo.",
        time: "10:44 AM",
      },
    ],
  },
  {
    id: 2,
    name: "Nadia Sultana",
    initials: "NS",
    channel: "Instagram",
    status: "Needs you",
    unread: 1,
    lastMessage: "Refund ta kibhabe korbo?",
    time: "8m",
    product: "Linen Kurta",
    productPrice: "৳1,250",
    tag: "Refund",
    messages: [
      {
        sender: "customer",
        text: "Apu Linen Kurta ta peyechi.",
        time: "10:31 AM",
      },
      {
        sender: "customer",
        text: "Size e problem hocche. Refund ta kibhabe korbo?",
        time: "10:32 AM",
      },
    ],
  },
  {
    id: 3,
    name: "Karim Hasan",
    initials: "KH",
    channel: "WhatsApp",
    status: "AI handling",
    unread: 0,
    lastMessage: "Okay, order ta confirm korun.",
    time: "15m",
    product: "Classic Oxford Shirt",
    productPrice: "৳1,800",
    tag: "Order",
    messages: [
      {
        sender: "customer",
        text: "Oxford shirt M size ache?",
        time: "10:24 AM",
      },
      {
        sender: "ai",
        text: "Ji, M size available ache. Price ৳1,800.",
        time: "10:25 AM",
      },
      {
        sender: "customer",
        text: "Delivery charge koto?",
        time: "10:26 AM",
      },
      {
        sender: "ai",
        text: "Dhakar moddhe ৳70, Dhakar baire courier charge applicable.",
        time: "10:26 AM",
      },
      {
        sender: "customer",
        text: "Okay, order ta confirm korun.",
        time: "10:27 AM",
      },
    ],
  },
  {
    id: 4,
    name: "Sadia Rahman",
    initials: "SR",
    channel: "Messenger",
    status: "AI handling",
    unread: 0,
    lastMessage: "Abar stock e ashbe?",
    time: "23m",
    product: "Embroidered Polo",
    productPrice: "৳1,100",
    tag: "Restock",
    messages: [
      {
        sender: "customer",
        text: "Embroidered Polo ta nai?",
        time: "10:10 AM",
      },
      {
        sender: "ai",
        text: "Ekhon stock out. Abar stock e ashle janate pari.",
        time: "10:11 AM",
      },
      {
        sender: "customer",
        text: "Abar stock e ashbe?",
        time: "10:12 AM",
      },
    ],
  },
  {
    id: 5,
    name: "Tanvir Chowdhury",
    initials: "TC",
    channel: "Instagram",
    status: "Needs you",
    unread: 1,
    lastMessage: "Product ta damaged chilo.",
    time: "31m",
    product: "Premium Panjabi",
    productPrice: "৳1,500",
    tag: "Complaint",
    messages: [
      {
        sender: "customer",
        text: "Bhai, product ta damaged chilo.",
        time: "9:58 AM",
      },
      {
        sender: "customer",
        text: "Photo pathacchi. Please solve kore den.",
        time: "9:59 AM",
      },
    ],
  },
];

const quickReplies = [
  "Ji, available ache.",
  "Dhakar moddhe delivery ৳70.",
  "Order ta confirm kore dicchi.",
];

export default function InboxPage() {
  const [activeId, setActiveId] = useState(1);
  const [filter, setFilter] = useState<"All" | Channel>("All");
  const [query, setQuery] = useState("");
  const [draft, setDraft] = useState("");
  const [takenOver, setTakenOver] = useState<number[]>([]);

  const active =
    conversations.find((item) => item.id === activeId) ?? conversations[0];

  const filtered = useMemo(() => {
    return conversations.filter((item) => {
      const channelMatch = filter === "All" || item.channel === filter;

      const queryMatch =
        !query ||
        item.name.toLowerCase().includes(query.toLowerCase()) ||
        item.lastMessage.toLowerCase().includes(query.toLowerCase()) ||
        item.product.toLowerCase().includes(query.toLowerCase());

      return channelMatch && queryMatch;
    });
  }, [filter, query]);

  const isTakenOver = takenOver.includes(active.id);

  const canAutoHandle =
    active.status === "AI handling" && !isTakenOver;

  function useQuickReply(text: string) {
    setDraft(text);
  }

  function takeOver() {
    setTakenOver((items) =>
      items.includes(active.id) ? items : [...items, active.id]
    );
  }

  function returnToAI() {
    setTakenOver((items) =>
      items.filter((id) => id !== active.id)
    );
  }

  function sendMessage() {
    if (!draft.trim()) return;

    setDraft("");
  }

  return (
    <div className="h-[calc(100vh-108px)] min-h-[650px] overflow-hidden rounded-2xl border border-[#e5e7ee] bg-white shadow-[0_8px_30px_rgba(24,30,50,0.04)]">
      <div className="flex h-full min-w-0">

        {/* =========================================================
            LEFT — CONVERSATION LIST
        ========================================================= */}
        <aside className="flex w-[330px] shrink-0 flex-col border-r border-[#e8eaf0] bg-[#fbfbfc]">

          <div className="border-b border-[#e8eaf0] p-4">

            <div className="flex items-center justify-between">
              <div>
                <h2 className="text-sm font-bold text-[#1c2131]">
                  Conversations
                </h2>

                <p className="mt-1 text-[10px] text-[#8b93a5]">
                  18 active conversations
                </p>
              </div>

              <span className="rounded-full bg-[#f0f0ff] px-2 py-1 text-[9px] font-bold text-[#5557d9]">
                3 need you
              </span>
            </div>

            {/* Search */}
            <div className="mt-4 flex h-9 items-center gap-2 rounded-xl border border-[#e3e6ed] bg-white px-3">
              <Search
                size={14}
                className="text-[#9ca3b2]"
              />

              <input
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Search conversations..."
                className="w-full bg-transparent text-[11px] outline-none placeholder:text-[#a0a7b6]"
              />
            </div>

            {/* Filters */}
            <div className="mt-3 flex gap-1.5 overflow-x-auto">
              {(
                ["All", "Messenger", "Instagram", "WhatsApp"] as const
              ).map((item) => (
                <button
                  key={item}
                  onClick={() => setFilter(item)}
                  className={`whitespace-nowrap rounded-lg px-2.5 py-1.5 text-[9px] font-bold transition ${
                    filter === item
                      ? "bg-[#5b5ce2] text-white"
                      : "bg-white text-[#737c8f] hover:bg-[#f0f1f5]"
                  }`}
                >
                  {item}
                </button>
              ))}
            </div>
          </div>

          {/* Conversation items */}
          <div className="flex-1 overflow-y-auto">
            {filtered.length === 0 ? (
              <div className="p-6 text-center">
                <p className="text-xs font-semibold text-[#656e80]">
                  No conversations found
                </p>

                <p className="mt-1 text-[10px] text-[#9aa1b0]">
                  Try another search or channel.
                </p>
              </div>
            ) : (
              filtered.map((conversation) => (
                <button
                  key={conversation.id}
                  onClick={() => setActiveId(conversation.id)}
                  className={`flex w-full gap-3 border-b border-[#eef0f4] px-4 py-4 text-left transition ${
                    active.id === conversation.id
                      ? "bg-white shadow-[inset_3px_0_#5b5ce2]"
                      : "hover:bg-white"
                  }`}
                >
                  <Avatar
                    initials={conversation.initials}
                    channel={conversation.channel}
                  />

                  <div className="min-w-0 flex-1">

                    <div className="flex items-center justify-between gap-2">
                      <p className="truncate text-xs font-bold text-[#272c3c]">
                        {conversation.name}
                      </p>

                      <span className="shrink-0 text-[9px] text-[#9aa1b0]">
                        {conversation.time}
                      </span>
                    </div>

                    <div className="mt-1 flex items-center gap-1.5">
                      <ChannelIcon channel={conversation.channel} />

                      <p className="truncate text-[10px] text-[#7d8699]">
                        {conversation.lastMessage}
                      </p>
                    </div>

                    <div className="mt-2 flex items-center justify-between">

                      <span
                        className={`rounded-full px-2 py-0.5 text-[8px] font-bold ${
                          conversation.status === "Needs you"
                            ? "bg-[#fff0ef] text-[#d65353]"
                            : "bg-[#edf8f2] text-[#1b9b61]"
                        }`}
                      >
                        {conversation.status}
                      </span>

                      {conversation.unread > 0 && (
                        <span className="grid h-5 min-w-5 place-items-center rounded-full bg-[#5b5ce2] px-1 text-[8px] font-bold text-white">
                          {conversation.unread}
                        </span>
                      )}

                    </div>
                  </div>
                </button>
              ))
            )}
          </div>
        </aside>

        {/* =========================================================
            CENTER — CHAT
        ========================================================= */}
        <main className="flex min-w-0 flex-1 flex-col">

          {/* Header */}
          <header className="flex h-[68px] shrink-0 items-center gap-3 border-b border-[#e8eaf0] px-5">

            <button
              className="rounded-lg p-1.5 text-[#8a92a3] hover:bg-[#f5f6f9] lg:hidden"
              aria-label="Back"
            >
              <ArrowLeft size={17} />
            </button>

            <Avatar
              initials={active.initials}
              channel={active.channel}
            />

            <div className="min-w-0 flex-1">

              <div className="flex items-center gap-2">

                <h3 className="truncate text-xs font-bold text-[#252a3a]">
                  {active.name}
                </h3>

                <ChannelIcon channel={active.channel} />
              </div>

              <p className="mt-0.5 text-[10px] text-[#8c94a5]">
                {isTakenOver
                  ? "You are handling this conversation"
                  : canAutoHandle
                    ? "AI is handling routine messages"
                    : "Requires owner attention"}
              </p>

            </div>

            <button
              className="rounded-lg p-2 text-[#7e8799] hover:bg-[#f5f6f9]"
              aria-label="Call"
            >
              <Phone size={16} />
            </button>

            <button
              className="rounded-lg p-2 text-[#7e8799] hover:bg-[#f5f6f9]"
              aria-label="More options"
            >
              <MoreHorizontal size={17} />
            </button>

          </header>

          {/* Messages */}
          <div className="flex-1 overflow-y-auto bg-[#f8f9fb] px-5 py-6">

            <div className="mx-auto max-w-2xl space-y-4">

              <div className="text-center">
                <span className="rounded-full bg-white px-3 py-1 text-[9px] font-semibold text-[#9aa1b0] shadow-sm">
                  Today
                </span>
              </div>

              {active.messages.map((message, index) => (
                <MessageBubble
                  key={`${active.id}-${index}`}
                  message={message}
                />
              ))}

              {/* Escalation notice */}
              {active.status === "Needs you" && !isTakenOver && (
                <div className="mx-auto max-w-lg rounded-2xl border border-[#f4d7d4] bg-[#fff8f7] p-4">

                  <div className="flex items-start gap-3">

                    <div className="grid h-8 w-8 shrink-0 place-items-center rounded-lg bg-[#fff0ef] text-[#d65353]">
                      <AlertTriangle size={15} />
                    </div>

                    <div>
                      <p className="text-[11px] font-bold text-[#3a2b2a]">
                        Owner attention required
                      </p>

                      <p className="mt-1 text-[10px] leading-5 text-[#7c6664]">
                        This conversation involves a sensitive topic.
                        The AI has paused auto-replies and prepared a
                        suggested response for you.
                      </p>
                    </div>

                  </div>
                </div>
              )}

              {/* AI suggestion */}
              {active.id === 1 && (
                <div className="mx-auto max-w-lg rounded-2xl border border-[#dddffb] bg-white p-4 shadow-sm">

                  <div className="flex items-center gap-2">

                    <div className="grid h-7 w-7 place-items-center rounded-lg bg-[#f0f0ff] text-[#5557d9]">
                      <Sparkles size={14} />
                    </div>

                    <div>
                      <p className="text-[10px] font-bold text-[#31364a]">
                        AI suggested response
                      </p>

                      <p className="text-[9px] text-[#9aa1b0]">
                        Within your price rules
                      </p>
                    </div>

                  </div>

                  <p className="mt-3 rounded-xl bg-[#f8f8ff] p-3 text-[11px] leading-5 text-[#4e566a]">
                    “Bhai, ৳1,300 e deya possible na. Apnar jonno ৳1,350 final korte parbo. Confirm korben?”
                  </p>

                  <div className="mt-3 flex gap-2">

                    <button
                      onClick={() =>
                        setDraft(
                          "Bhai, ৳1,300 e deya possible na. Apnar jonno ৳1,350 final korte parbo. Confirm korben?"
                        )
                      }
                      className="flex-1 rounded-lg bg-[#5b5ce2] px-3 py-2 text-[10px] font-bold text-white hover:bg-[#4f51d8]"
                    >
                      Use suggestion
                    </button>

                    <button
                      onClick={takeOver}
                      className="rounded-lg border border-[#e1e4eb] bg-white px-3 py-2 text-[10px] font-bold text-[#626b7e] hover:bg-[#f7f8fa]"
                    >
                      Take over
                    </button>

                  </div>
                </div>
              )}

            </div>
          </div>

          {/* Composer */}
          <div className="border-t border-[#e7e9ef] bg-white p-4">

            {isTakenOver ? (
              <div className="mb-3 flex items-center justify-between rounded-xl bg-[#edf8f2] px-3 py-2">

                <div className="flex items-center gap-2 text-[#1b9b61]">
                  <UserRound size={14} />

                  <span className="text-[10px] font-bold">
                    You are now handling this conversation
                  </span>
                </div>

                <button
                  onClick={returnToAI}
                  className="text-[9px] font-bold text-[#1b9b61] hover:underline"
                >
                  Return to AI
                </button>

              </div>
            ) : (
              <div className="mb-2 flex gap-1.5 overflow-x-auto">

                {quickReplies.map((reply) => (
                  <button
                    key={reply}
                    onClick={() => useQuickReply(reply)}
                    className="whitespace-nowrap rounded-full border border-[#e3e5eb] px-2.5 py-1.5 text-[9px] font-medium text-[#6f788b] hover:border-[#cfd1f6] hover:bg-[#f7f7ff] hover:text-[#5557d9]"
                  >
                    {reply}
                  </button>
                ))}

              </div>
            )}

            <div className="flex items-end gap-2 rounded-xl border border-[#dfe2e9] bg-[#fafbfc] p-2 focus-within:border-[#bfc1f1]">

              <button
                className="rounded-lg p-2 text-[#9098a8] hover:bg-white"
                aria-label="Attach file"
              >
                <Paperclip size={16} />
              </button>

              <textarea
                value={draft}
                onChange={(e) => setDraft(e.target.value)}
                rows={1}
                placeholder={
                  isTakenOver
                    ? "Type your reply..."
                    : "AI is handling this conversation..."
                }
                className="max-h-24 min-h-[34px] flex-1 resize-none bg-transparent px-1 py-2 text-[11px] outline-none placeholder:text-[#a0a7b5]"
              />

              <button
                disabled={!draft.trim()}
                onClick={sendMessage}
                className="grid h-8 w-8 place-items-center rounded-lg bg-[#5b5ce2] text-white disabled:cursor-not-allowed disabled:opacity-40"
                aria-label="Send message"
              >
                <Send size={14} />
              </button>

            </div>

            <div className="mt-2 flex items-center justify-between px-1">

              <span className="text-[9px] text-[#a1a8b6]">
                {isTakenOver
                  ? "Human reply mode"
                  : "AI replies follow your business rules"}
              </span>

              <span className="text-[9px] text-[#a1a8b6]">
                Enter to send
              </span>

            </div>

          </div>
        </main>

        {/* =========================================================
            RIGHT — CUSTOMER DETAILS
        ========================================================= */}
        <aside className="hidden w-[270px] shrink-0 border-l border-[#e8eaf0] bg-white xl:block">

          <div className="border-b border-[#e8eaf0] p-5">

            <p className="text-[9px] font-bold uppercase tracking-[0.12em] text-[#9aa1b0]">
              Customer
            </p>

            <div className="mt-4 flex items-center gap-3">

              <div className="grid h-11 w-11 place-items-center rounded-full bg-[#e9eaff] text-xs font-bold text-[#5557d9]">
                {active.initials}
              </div>

              <div>
                <p className="text-xs font-bold text-[#252a3a]">
                  {active.name}
                </p>

                <p className="mt-1 text-[9px] text-[#8c94a5]">
                  {active.channel}
                </p>
              </div>

            </div>
          </div>

          <div className="space-y-5 p-5">

            <InfoBlock label="Conversation status">
              <StatusPill
                status={
                  isTakenOver
                    ? "Human handling"
                    : active.status
                }
              />
            </InfoBlock>

            <InfoBlock label="Product">

              <div className="rounded-xl border border-[#e8eaf0] p-3">

                <p className="text-[10px] font-bold text-[#31374a]">
                  {active.product}
                </p>

                <p className="mt-1 text-[10px] text-[#7d8699]">
                  {active.productPrice}
                </p>

                <button className="mt-2 text-[9px] font-bold text-[#5557d9]">
                  View product
                </button>

              </div>

            </InfoBlock>

            <InfoBlock label="Intent">

              <div className="flex flex-wrap gap-1.5">

                <span className="rounded-full bg-[#f0f0ff] px-2 py-1 text-[9px] font-bold text-[#5557d9]">
                  {active.tag}
                </span>

                <span className="rounded-full bg-[#f3f4f7] px-2 py-1 text-[9px] font-medium text-[#70798b]">
                  Returning buyer
                </span>

              </div>

            </InfoBlock>

            <InfoBlock label="AI guardrails">

              <div className="space-y-2">

                <Guardrail
                  label="Routine replies"
                  enabled
                />

                <Guardrail
                  label="Owner escalation"
                  enabled
                />

                <Guardrail
                  label="Below-floor negotiation"
                  enabled
                />

              </div>

            </InfoBlock>

            <div className="rounded-xl bg-[#f8f9fb] p-3">

              <div className="flex items-start gap-2">

                <Bot
                  size={14}
                  className="mt-0.5 text-[#5557d9]"
                />

                <p className="text-[9px] leading-4 text-[#7c8598]">
                  Only the relevant message and product context are
                  sent to the AI. Full customer history is not
                  unnecessarily exposed.
                </p>

              </div>

            </div>

          </div>
        </aside>

      </div>
    </div>
  );
}

/* ===============================================================
   AVATAR
================================================================ */

function Avatar({
  initials,
  channel,
}: {
  initials: string;
  channel: Channel;
}) {
  return (
    <div className="relative grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[#e9eaff] text-[10px] font-bold text-[#5557d9]">

      {initials}

      <span className="absolute -bottom-0.5 -right-0.5 grid h-4 w-4 place-items-center rounded-full border-2 border-white bg-white">
        <ChannelIcon
          channel={channel}
          size={9}
        />
      </span>

    </div>
  );
}

/* ===============================================================
   CHANNEL ICON
================================================================ */

function ChannelIcon({
  channel,
  size = 11,
}: {
  channel: Channel;
  size?: number;
}) {
  if (channel === "Instagram") {
    return (
      <MessageCircle
        size={size}
        className="text-[#c54e85]"
      />
    );
  }

  if (channel === "WhatsApp") {
    return (
      <MessageCircle
        size={size}
        className="text-[#1b9b61]"
      />
    );
  }

  return (
    <MessageCircle
      size={size}
      className="text-[#4f73d9]"
    />
  );
}

/* ===============================================================
   MESSAGE BUBBLE
================================================================ */

function MessageBubble({
  message,
}: {
  message: {
    sender: "customer" | "ai" | "owner";
    text: string;
    time: string;
  };
}) {
  const mine = message.sender !== "customer";

  return (
    <div
      className={`flex ${
        mine ? "justify-end" : "justify-start"
      }`}
    >
      <div
        className={`max-w-[75%] ${
          mine ? "items-end" : "items-start"
        } flex flex-col`}
      >

        {message.sender === "ai" && (
          <span className="mb-1 flex items-center gap-1 text-[8px] font-bold text-[#777fe1]">
            <Bot size={9} />
            AI Copilot
          </span>
        )}

        {message.sender === "owner" && (
          <span className="mb-1 text-[8px] font-bold text-[#7c8495]">
            You
          </span>
        )}

        <div
          className={`rounded-2xl px-3.5 py-2.5 text-[11px] leading-5 ${
            message.sender === "customer"
              ? "rounded-tl-md bg-white text-[#4f586b] shadow-sm"
              : "rounded-tr-md bg-[#5b5ce2] text-white"
          }`}
        >
          {message.text}
        </div>

        <span className="mt-1 flex items-center gap-1 text-[8px] text-[#a0a7b5]">

          {message.time}

          {mine && (
            <CheckCheck size={10} />
          )}

        </span>

      </div>
    </div>
  );
}

/* ===============================================================
   INFO BLOCK
================================================================ */

function InfoBlock({
  label,
  children,
}: {
  label: string;
  children: React.ReactNode;
}) {
  return (
    <div>

      <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
        {label}
      </p>

      {children}

    </div>
  );
}

/* ===============================================================
   STATUS
================================================================ */

function StatusPill({
  status,
}: {
  status: string;
}) {
  const human = status === "Human handling";
  const danger = status === "Needs you";

  return (
    <span
      className={`inline-flex rounded-full px-2.5 py-1 text-[9px] font-bold ${
        human
          ? "bg-[#f0f0ff] text-[#5557d9]"
          : danger
            ? "bg-[#fff0ef] text-[#d65353]"
            : "bg-[#edf8f2] text-[#1b9b61]"
      }`}
    >
      {status}
    </span>
  );
}

/* ===============================================================
   GUARDRAIL
================================================================ */

function Guardrail({
  label,
  enabled,
}: {
  label: string;
  enabled: boolean;
}) {
  return (
    <div className="flex items-center justify-between rounded-lg bg-[#f8f9fb] px-2.5 py-2">

      <span className="text-[9px] text-[#6f788b]">
        {label}
      </span>

      <span
        className={`h-1.5 w-1.5 rounded-full ${
          enabled
            ? "bg-[#1b9b61]"
            : "bg-[#c3c7d0]"
        }`}
      />

    </div>
  );
}