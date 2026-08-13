"use client";

import {
  CalendarDays,
  Check,
  ChevronDown,
  Clock3,
  Image as ImageIcon,
  MessageCircle,
  MoreHorizontal,
  Pencil,
  Plus,
  RefreshCw,
  Send,
  Sparkles,
  Upload,
} from "lucide-react";
import { useState } from "react";

type ContentStatus =
  | "Draft"
  | "AI Generated"
  | "Needs approval"
  | "Approved"
  | "Scheduled";

type Platform = "Facebook" | "Instagram";

type ContentItem = {
  id: number;
  product: string;
  status: ContentStatus;
  platforms: Platform[];
  caption: string;
  time: string;
  image: string;
  engagement: string;
};

const initialContent: ContentItem[] = [
  {
    id: 1,
    product: "Premium Panjabi",
    status: "Needs approval",
    platforms: ["Facebook", "Instagram"],
    caption:
      "Elevate your festive style with our Premium Panjabi. Crafted for a comfortable fit with a refined traditional look. Perfect for Eid, weddings, and special occasions. Order yours today.",
    time: "Created 8 min ago",
    image: "Panjabi",
    engagement: "High",
  },
  {
    id: 2,
    product: "Linen Kurta",
    status: "Approved",
    platforms: ["Instagram"],
    caption:
      "Light, comfortable and effortlessly stylish. Our Linen Kurta is made for warm days and easy everyday dressing.",
    time: "Approved 42 min ago",
    image: "Kurta",
    engagement: "High",
  },
  {
    id: 3,
    product: "Classic Oxford Shirt",
    status: "Scheduled",
    platforms: ["Facebook", "Instagram"],
    caption:
      "A timeless Oxford shirt for workdays, weekends and everything in between. Clean design, comfortable fit.",
    time: "Tomorrow · 10:00 AM",
    image: "Oxford",
    engagement: "Medium",
  },
  {
    id: 4,
    product: "Embroidered Polo",
    status: "Draft",
    platforms: ["Facebook"],
    caption:
      "A subtle embroidered finish that gives your everyday look a little more character.",
    time: "Created yesterday",
    image: "Polo",
    engagement: "Low",
  },
];

const products = [
  {
    name: "Premium Panjabi",
    price: "৳1,500",
    color: "from-[#d9d5c7] to-[#b7b09f]",
  },
  {
    name: "Linen Kurta",
    price: "৳1,250",
    color: "from-[#d8ded6] to-[#aebbb0]",
  },
  {
    name: "Classic Oxford Shirt",
    price: "৳1,800",
    color: "from-[#c9d5e2] to-[#8fa4ba]",
  },
  {
    name: "Embroidered Polo",
    price: "৳1,100",
    color: "from-[#d8cfd0] to-[#a9969a]",
  },
];

export default function MarketingPage() {
  const [content, setContent] = useState(initialContent);
  const [selectedId, setSelectedId] = useState(1);
  const [selectedProduct, setSelectedProduct] =
    useState(products[0].name);

  const [platform, setPlatform] = useState<Platform[]>([
    "Facebook",
    "Instagram",
  ]);

  const [caption, setCaption] = useState(
    initialContent[0].caption
  );

  const [editing, setEditing] = useState(false);
  const [generated, setGenerated] = useState(false);
  const [published, setPublished] = useState(false);
  const [scheduled, setScheduled] = useState(false);

  const selected =
    content.find((item) => item.id === selectedId) ??
    content[0];

  const currentProduct =
    products.find(
      (item) => item.name === selectedProduct
    ) ?? products[0];

  function selectContent(item: ContentItem) {
    setSelectedId(item.id);
    setSelectedProduct(item.product);
    setCaption(item.caption);
    setEditing(false);
    setGenerated(item.status === "AI Generated");
    setPublished(false);
    setScheduled(item.status === "Scheduled");

    setPlatform(item.platforms);
  }

  function selectProduct(name: string) {
    setSelectedProduct(name);

    const existing = content.find(
      (item) => item.product === name
    );

    if (existing) {
      selectContent(existing);
      return;
    }

    setCaption("");
    setGenerated(false);
  }

  function togglePlatform(item: Platform) {
    setPlatform((current) =>
      current.includes(item)
        ? current.filter((value) => value !== item)
        : [...current, item]
    );
  }

  function generateCaption() {
    const generatedCaption =
      selectedProduct === "Premium Panjabi"
        ? "Elevate your festive style with our Premium Panjabi. Crafted for a comfortable fit with a refined traditional look. Perfect for Eid, weddings, and special occasions. Order yours today."
        : selectedProduct === "Linen Kurta"
          ? "Light, comfortable and effortlessly stylish. Our Linen Kurta is made for warm days and easy everyday dressing."
          : selectedProduct === "Classic Oxford Shirt"
            ? "A timeless Oxford shirt for workdays, weekends and everything in between. Clean design, comfortable fit."
            : "A subtle embroidered finish that gives your everyday look a little more character.";

    setCaption(generatedCaption);
    setGenerated(true);
    setEditing(false);

    setContent((items) =>
      items.map((item) =>
        item.id === selectedId
          ? {
              ...item,
              caption: generatedCaption,
              status: "Needs approval",
              platforms: platform,
            }
          : item
      )
    );
  }

  function approveContent() {
    setContent((items) =>
      items.map((item) =>
        item.id === selectedId
          ? {
              ...item,
              caption,
              status: "Approved",
              platforms: platform,
            }
          : item
      )
    );

    setGenerated(false);
    setEditing(false);
  }

  function publishNow() {
    setPublished(true);

    setContent((items) =>
      items.map((item) =>
        item.id === selectedId
          ? {
              ...item,
              caption,
              status: "Approved",
              platforms: platform,
            }
          : item
      )
    );
  }

  function scheduleContent() {
    setScheduled(true);

    setContent((items) =>
      items.map((item) =>
        item.id === selectedId
          ? {
              ...item,
              caption,
              status: "Scheduled",
              platforms: platform,
              time: "Tomorrow · 10:00 AM",
            }
          : item
      )
    );
  }

  return (
    <div className="space-y-5">

      {/* =========================================================
          HEADER
      ========================================================= */}

      <section className="rounded-2xl border border-[#e6e8f0] bg-white p-5">

        <div className="flex flex-col gap-5 lg:flex-row lg:items-center lg:justify-between">

          <div>

            <div className="flex items-center gap-2">

              <div className="grid h-10 w-10 place-items-center rounded-xl bg-[#f0f0ff] text-[#5557d9]">
                <Sparkles size={18} />
              </div>

              <div>
                <h2 className="text-sm font-bold text-[#1d2232]">
                  Product Marketing
                </h2>

                <p className="mt-1 text-[10px] text-[#8a92a4]">
                  Create, review and publish AI-assisted product content.
                </p>
              </div>

            </div>

          </div>

          <div className="flex flex-wrap gap-2">

            <Metric
              label="Drafts"
              value="4"
            />

            <Metric
              label="Needs approval"
              value="2"
              danger
            />

            <Metric
              label="Scheduled"
              value="6"
            />

          </div>

        </div>

      </section>

      {/* =========================================================
          WORKSPACE
      ========================================================= */}

      <section className="grid min-h-[720px] overflow-hidden rounded-2xl border border-[#e6e8f0] bg-white xl:grid-cols-[290px_1fr]">

        {/* =======================================================
            LEFT — CONTENT PIPELINE
        ======================================================= */}

        <aside className="border-b border-[#e8eaf0] xl:border-b-0 xl:border-r">

          <div className="flex items-center justify-between border-b border-[#eef0f4] px-4 py-4">

            <div>
              <p className="text-xs font-bold text-[#272c3c]">
                Content pipeline
              </p>

              <p className="mt-0.5 text-[9px] text-[#969eae]">
                4 product campaigns
              </p>
            </div>

            <button className="grid h-8 w-8 place-items-center rounded-lg bg-[#5b5ce2] text-white hover:bg-[#4f51d8]">
              <Plus size={15} />
            </button>

          </div>

          <div className="max-h-[680px] overflow-y-auto">

            {content.map((item) => (
              <button
                key={item.id}
                onClick={() => selectContent(item)}
                className={`w-full border-b border-[#eef0f4] px-4 py-4 text-left transition ${
                  selectedId === item.id
                    ? "bg-[#fafaff] shadow-[inset_3px_0_#5b5ce2]"
                    : "hover:bg-[#fafbfc]"
                }`}
              >

                <div className="flex gap-3">

                  <ProductThumb label={item.image} />

                  <div className="min-w-0 flex-1">

                    <div className="flex items-start justify-between gap-2">

                      <p className="truncate text-xs font-bold text-[#292e3e]">
                        {item.product}
                      </p>

                      <MoreHorizontal
                        size={14}
                        className="shrink-0 text-[#a1a8b5]"
                      />

                    </div>

                    <p className="mt-1 line-clamp-2 text-[9px] leading-4 text-[#8a92a4]">
                      {item.caption}
                    </p>

                    <div className="mt-2 flex items-center justify-between">

                      <StatusBadge status={item.status} />

                      <span className="text-[8px] text-[#a0a7b5]">
                        {item.time}
                      </span>

                    </div>

                  </div>

                </div>

              </button>
            ))}

          </div>

        </aside>

        {/* =======================================================
            CENTER — EDITOR
        ======================================================= */}

        <main className="min-w-0 bg-[#f8f9fb]">

          <div className="flex flex-col gap-3 border-b border-[#e8eaf0] bg-white px-5 py-4 sm:flex-row sm:items-center sm:justify-between">

            <div>

              <div className="flex items-center gap-2">

                <h3 className="text-sm font-bold text-[#252a3a]">
                  Content editor
                </h3>

                {generated && (
                  <span className="flex items-center gap-1 rounded-full bg-[#f0f0ff] px-2 py-1 text-[8px] font-bold text-[#5557d9]">
                    <Sparkles size={9} />
                    AI generated
                  </span>
                )}

              </div>

              <p className="mt-1 text-[9px] text-[#939bab]">
                Review before anything is published.
              </p>

            </div>

            <div className="flex gap-2">

              <button
                onClick={generateCaption}
                className="inline-flex items-center gap-2 rounded-lg border border-[#dfe2e9] bg-white px-3 py-2 text-[10px] font-bold text-[#596276] hover:bg-[#f7f8fa]"
              >
                <RefreshCw size={13} />
                Generate with AI
              </button>

              <button
                onClick={() => setEditing(!editing)}
                className="inline-flex items-center gap-2 rounded-lg bg-[#5b5ce2] px-3 py-2 text-[10px] font-bold text-white hover:bg-[#4f51d8]"
              >
                <Pencil size={13} />
                {editing ? "Done editing" : "Edit"}
              </button>

            </div>

          </div>

          <div className="space-y-5 p-5">

            {/* PRODUCT SELECTOR */}

            <div className="rounded-2xl border border-[#e5e7ee] bg-white p-4">

              <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">

                <div>
                  <p className="text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                    Product
                  </p>

                  <p className="mt-1 text-xs font-bold text-[#303649]">
                    Select the product to promote
                  </p>
                </div>

                <div className="relative">

                  <select
                    value={selectedProduct}
                    onChange={(e) =>
                      selectProduct(e.target.value)
                    }
                    className="appearance-none rounded-lg border border-[#e0e3e9] bg-white py-2 pl-3 pr-8 text-[10px] font-semibold text-[#596276] outline-none focus:border-[#bfc1f1]"
                  >
                    {products.map((product) => (
                      <option
                        key={product.name}
                        value={product.name}
                      >
                        {product.name}
                      </option>
                    ))}
                  </select>

                  <ChevronDown
                    size={12}
                    className="pointer-events-none absolute right-2.5 top-2.5 text-[#929aaa]"
                  />

                </div>

              </div>

            </div>

            {/* VISUAL + CAPTION */}

            <div className="grid gap-5 2xl:grid-cols-[.85fr_1.15fr]">

              {/* PRODUCT IMAGE */}

              <div className="rounded-2xl border border-[#e5e7ee] bg-white p-4">

                <div className="mb-3 flex items-center justify-between">

                  <div>
                    <p className="text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                      Product visual
                    </p>

                    <p className="mt-1 text-xs font-bold text-[#303649]">
                      {currentProduct.name}
                    </p>
                  </div>

                  <button className="rounded-lg border border-[#e1e4eb] p-2 text-[#7f8798] hover:bg-[#f7f8fa]">
                    <Upload size={14} />
                  </button>

                </div>

                <div
                  className={`relative flex aspect-[4/5] items-center justify-center overflow-hidden rounded-xl bg-gradient-to-br ${currentProduct.color}`}
                >

                  <div className="absolute inset-0 opacity-20">
                    <div className="absolute -right-10 -top-10 h-44 w-44 rounded-full border-[30px] border-white" />
                    <div className="absolute -bottom-20 -left-10 h-52 w-52 rounded-full border-[40px] border-white" />
                  </div>

                  <div className="relative text-center">

                    <div className="mx-auto grid h-20 w-20 place-items-center rounded-full border border-white/50 bg-white/30 text-white backdrop-blur">
                      <ImageIcon size={30} />
                    </div>

                    <p className="mt-4 text-sm font-bold text-white">
                      {currentProduct.name}
                    </p>

                    <p className="mt-1 text-xs font-medium text-white/80">
                      {currentProduct.price}
                    </p>

                    <p className="mt-3 text-[9px] text-white/70">
                      Product image preview
                    </p>

                  </div>

                </div>

                <button className="mt-3 flex w-full items-center justify-center gap-2 rounded-lg border border-dashed border-[#d8dbe4] py-2.5 text-[9px] font-bold text-[#7e8798] hover:bg-[#fafbfc]">
                  <Upload size={12} />
                  Replace product image
                </button>

              </div>

              {/* CAPTION */}

              <div className="rounded-2xl border border-[#e5e7ee] bg-white p-4">

                <div className="flex items-center justify-between">

                  <div>
                    <p className="text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                      AI caption
                    </p>

                    <p className="mt-1 text-xs font-bold text-[#303649]">
                      Seller-tone content
                    </p>
                  </div>

                  <div className="flex items-center gap-1.5 rounded-full bg-[#edf8f2] px-2.5 py-1">

                    <Check
                      size={10}
                      className="text-[#1b9b61]"
                    />

                    <span className="text-[8px] font-bold text-[#1b9b61]">
                      Tone matched
                    </span>

                  </div>

                </div>

                <div className="mt-4">

                  {editing ? (
                    <textarea
                      value={caption}
                      onChange={(e) =>
                        setCaption(e.target.value)
                      }
                      rows={9}
                      className="w-full resize-none rounded-xl border border-[#dfe2e9] bg-[#fafbfc] p-4 text-[11px] leading-6 text-[#4f586b] outline-none focus:border-[#bfc1f1]"
                    />
                  ) : (
                    <div className="min-h-[220px] rounded-xl border border-[#eef0f4] bg-[#fafbfc] p-4">

                      <p className="text-[11px] leading-6 text-[#4f586b]">
                        {caption ||
                          "Generate a caption to get started."}
                      </p>

                    </div>
                  )}

                </div>

                <div className="mt-4 grid grid-cols-3 gap-2">

                  <Quality
                    label="Tone"
                    value="98%"
                  />

                  <Quality
                    label="Clarity"
                    value="94%"
                  />

                  <Quality
                    label="Brand fit"
                    value="96%"
                  />

                </div>

                {/* PLATFORMS */}

                <div className="mt-5">

                  <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                    Publishing platforms
                  </p>

                  <div className="flex flex-wrap gap-2">

                    <PlatformButton
                      platform="Facebook"
                      selected={platform.includes(
                        "Facebook"
                      )}
                      onClick={() =>
                        togglePlatform("Facebook")
                      }
                    />

                    <PlatformButton
                      platform="Instagram"
                      selected={platform.includes(
                        "Instagram"
                      )}
                      onClick={() =>
                        togglePlatform("Instagram")
                      }
                    />

                  </div>

                </div>

              </div>

            </div>

            {/* SOCIAL PREVIEW */}

            <div className="rounded-2xl border border-[#e5e7ee] bg-white p-4">

              <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">

                <div>
                  <p className="text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                    Preview
                  </p>

                  <p className="mt-1 text-xs font-bold text-[#303649]">
                    How your post will look
                  </p>
                </div>

                <div className="flex gap-1.5">

                  {platform.includes("Facebook") && (
                    <span className="flex items-center gap-1 rounded-full bg-[#eef3ff] px-2 py-1 text-[8px] font-bold text-[#4f73d9]">
                      <MessageCircle size={9} />
                      Facebook
                    </span>
                  )}

                  {platform.includes("Instagram") && (
                    <span className="flex items-center gap-1 rounded-full bg-[#fff0f6] px-2 py-1 text-[8px] font-bold text-[#c54e85]">
                      <MessageCircle size={9} />
                      Instagram
                    </span>
                  )}

                </div>

              </div>

              <div className="mt-4 max-w-md rounded-xl border border-[#e8eaf0] bg-white shadow-sm">

                <div className="flex items-center gap-2 border-b border-[#eef0f4] p-3">

                  <div className="grid h-7 w-7 place-items-center rounded-full bg-[#e9eaff] text-[8px] font-bold text-[#5557d9]">
                    AI
                  </div>

                  <div>
                    <p className="text-[9px] font-bold text-[#303649]">
                      Your Business
                    </p>

                    <p className="text-[8px] text-[#a0a7b5]">
                      Just now
                    </p>
                  </div>

                </div>

                <div
                  className={`mx-3 mt-3 flex aspect-[16/9] items-center justify-center rounded-lg bg-gradient-to-br ${currentProduct.color}`}
                >
                  <div className="text-center text-white">

                    <ImageIcon
                      size={24}
                      className="mx-auto"
                    />

                    <p className="mt-2 text-[9px] font-bold">
                      {currentProduct.name}
                    </p>

                  </div>
                </div>

                <div className="p-3">

                  <p className="text-[10px] leading-5 text-[#50596b]">
                    {caption ||
                      "Your caption will appear here."}
                  </p>

                </div>

              </div>

            </div>

          </div>

        </main>

        {/* =======================================================
            RIGHT — PUBLISHING
        ======================================================= */}

        <aside className="hidden w-[275px] shrink-0 border-l border-[#e8eaf0] bg-white 2xl:block">

          <div className="border-b border-[#e8eaf0] p-5">

            <p className="text-[9px] font-bold uppercase tracking-[0.12em] text-[#9aa1b0]">
              Publishing
            </p>

            <h3 className="mt-1 text-sm font-bold text-[#252a3a]">
              Final review
            </h3>

            <p className="mt-1 text-[9px] leading-4 text-[#929aaa]">
              Nothing is published without approval.
            </p>

          </div>

          <div className="space-y-5 p-5">

            {/* APPROVAL */}

            <div>

              <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                Approval status
              </p>

              <div className="rounded-xl border border-[#e8eaf0] p-3">

                <div className="flex items-center gap-2">

                  {selected.status === "Approved" ||
                  published ||
                  scheduled ? (
                    <div className="grid h-7 w-7 place-items-center rounded-lg bg-[#edf8f2] text-[#1b9b61]">
                      <Check size={14} />
                    </div>
                  ) : (
                    <div className="grid h-7 w-7 place-items-center rounded-lg bg-[#fff7e8] text-[#b97809]">
                      <Clock3 size={14} />
                    </div>
                  )}

                  <div>

                    <p className="text-[10px] font-bold text-[#303649]">
                      {published
                        ? "Published"
                        : scheduled
                          ? "Scheduled"
                          : selected.status ===
                              "Approved"
                            ? "Approved"
                            : "Waiting for approval"}
                    </p>

                    <p className="text-[8px] text-[#929aaa]">
                      {published
                        ? "Content is ready on your selected platforms."
                        : scheduled
                          ? "Scheduled for tomorrow at 10:00 AM."
                          : "Owner review is required."}
                    </p>

                  </div>

                </div>

              </div>

            </div>

            {/* CHECKLIST */}

            <div>

              <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                Pre-publish checklist
              </p>

              <div className="space-y-2">

                <Checklist
                  label="Product selected"
                  checked={!!selectedProduct}
                />

                <Checklist
                  label="Caption generated"
                  checked={!!caption}
                />

                <Checklist
                  label="Seller tone matched"
                  checked
                />

                <Checklist
                  label="Platform selected"
                  checked={platform.length > 0}
                />

                <Checklist
                  label="Owner approval"
                  checked={
                    selected.status === "Approved" ||
                    published ||
                    scheduled
                  }
                />

              </div>

            </div>

            {/* ACTIONS */}

            <div>

              <p className="mb-2 text-[9px] font-bold uppercase tracking-[0.1em] text-[#9aa1b0]">
                Actions
              </p>

              <div className="space-y-2">

                <button
                  onClick={approveContent}
                  disabled={
                    selected.status === "Approved" ||
                    published ||
                    scheduled
                  }
                  className={`flex w-full items-center justify-center gap-2 rounded-xl px-3 py-2.5 text-[10px] font-bold ${
                    selected.status === "Approved" ||
                    published ||
                    scheduled
                      ? "cursor-not-allowed bg-[#edf8f2] text-[#1b9b61]"
                      : "bg-[#5b5ce2] text-white hover:bg-[#4f51d8]"
                  }`}
                >
                  <Check size={13} />

                  {selected.status === "Approved" ||
                  published ||
                  scheduled
                    ? "Approved"
                    : "Approve content"}
                </button>

                <button
                  onClick={scheduleContent}
                  disabled={
                    selected.status !== "Approved" &&
                    !published &&
                    !scheduled
                  }
                  className="flex w-full items-center justify-center gap-2 rounded-xl border border-[#dfe2e9] bg-white px-3 py-2.5 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa] disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <CalendarDays size={13} />
                  Schedule
                </button>

                <button
                  onClick={publishNow}
                  disabled={
                    selected.status !== "Approved" &&
                    !published &&
                    !scheduled
                  }
                  className="flex w-full items-center justify-center gap-2 rounded-xl border border-[#dfe2e9] bg-white px-3 py-2.5 text-[10px] font-bold text-[#687286] hover:bg-[#f7f8fa] disabled:cursor-not-allowed disabled:opacity-40"
                >
                  <Send size={13} />
                  Publish now
                </button>

              </div>

            </div>

            {/* SAFETY */}

            <div className="rounded-xl bg-[#f8f9fb] p-3">

              <div className="flex items-start gap-2">

                <Sparkles
                  size={13}
                  className="mt-0.5 shrink-0 text-[#5557d9]"
                />

                <p className="text-[9px] leading-4 text-[#7d8698]">
                  The Copilot can prepare content automatically,
                  but publishing remains an owner-controlled action.
                </p>

              </div>

            </div>

          </div>

        </aside>

      </section>

      {/* =========================================================
          SUCCESS MESSAGE
      ========================================================= */}

      {(published || scheduled) && (
        <div className="rounded-2xl border border-[#ccebdc] bg-[#f3fbf6] p-4">

          <div className="flex items-center gap-3">

            <div className="grid h-9 w-9 place-items-center rounded-xl bg-[#e0f5e9] text-[#1b9b61]">
              <Check size={17} />
            </div>

            <div>

              <p className="text-[10px] font-bold text-[#28543d]">
                {published
                  ? "Content published successfully."
                  : "Content scheduled successfully."}
              </p>

              <p className="mt-1 text-[9px] text-[#6d8878]">
                {published
                  ? "The approved post has been sent to the selected platforms."
                  : "The approved post is scheduled for tomorrow at 10:00 AM."}
              </p>

            </div>

          </div>

        </div>
      )}

    </div>
  );
}

/* ===============================================================
   METRIC
================================================================ */

function Metric({
  label,
  value,
  danger = false,
}: {
  label: string;
  value: string;
  danger?: boolean;
}) {
  return (
    <div
      className={`rounded-xl px-3 py-2 ${
        danger
          ? "bg-[#fff0ef]"
          : "bg-[#f7f8fa]"
      }`}
    >
      <p className="text-[8px] text-[#8991a3]">
        {label}
      </p>

      <p
        className={`mt-0.5 text-sm font-bold ${
          danger
            ? "text-[#d65353]"
            : "text-[#303649]"
        }`}
      >
        {value}
      </p>
    </div>
  );
}

/* ===============================================================
   PRODUCT THUMB
================================================================ */

function ProductThumb({
  label,
}: {
  label: string;
}) {
  return (
    <div className="grid h-11 w-11 shrink-0 place-items-center rounded-xl bg-[#eef0f5] text-[#8a92a4]">
      <ImageIcon size={17} />

      <span className="sr-only">
        {label}
      </span>
    </div>
  );
}

/* ===============================================================
   STATUS BADGE
================================================================ */

function StatusBadge({
  status,
}: {
  status: ContentStatus;
}) {
  const config: Record<
    ContentStatus,
    string
  > = {
    Draft: "bg-[#f3f4f7] text-[#737c8f]",
    "AI Generated":
      "bg-[#f0f0ff] text-[#5557d9]",
    "Needs approval":
      "bg-[#fff7e8] text-[#b97809]",
    Approved:
      "bg-[#edf8f2] text-[#1b9b61]",
    Scheduled:
      "bg-[#eef3ff] text-[#4f73d9]",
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
   QUALITY
================================================================ */

function Quality({
  label,
  value,
}: {
  label: string;
  value: string;
}) {
  return (
    <div className="rounded-xl bg-[#f8f9fb] p-3">

      <p className="text-[8px] text-[#929aaa]">
        {label}
      </p>

      <div className="mt-1 flex items-center gap-2">

        <div className="h-1.5 flex-1 overflow-hidden rounded-full bg-[#e8eaf0]">

          <div
            className="h-full rounded-full bg-[#5b5ce2]"
            style={{
              width: value,
            }}
          />

        </div>

        <span className="text-[9px] font-bold text-[#596276]">
          {value}
        </span>

      </div>

    </div>
  );
}

/* ===============================================================
   PLATFORM BUTTON
================================================================ */

function PlatformButton({
  platform,
  selected,
  onClick,
}: {
  platform: Platform;
  selected: boolean;
  onClick: () => void;
}) {
  return (
    <button
      onClick={onClick}
      className={`flex items-center gap-2 rounded-lg border px-3 py-2 text-[9px] font-bold transition ${
        selected
          ? "border-[#cfd1f6] bg-[#f5f5ff] text-[#5557d9]"
          : "border-[#e1e4eb] bg-white text-[#858da0]"
      }`}
    >
      <MessageCircle size={12} />

      {platform}

      {selected && (
        <Check size={11} />
      )}
    </button>
  );
}

/* ===============================================================
   CHECKLIST
================================================================ */

function Checklist({
  label,
  checked,
}: {
  label: string;
  checked: boolean;
}) {
  return (
    <div className="flex items-center gap-2 rounded-lg bg-[#f8f9fb] px-3 py-2">

      <div
        className={`grid h-5 w-5 place-items-center rounded-full ${
          checked
            ? "bg-[#e2f5e9] text-[#1b9b61]"
            : "bg-[#eef0f4] text-[#9aa1b0]"
        }`}
      >
        {checked && (
          <Check size={11} />
        )}
      </div>

      <span
        className={`text-[9px] ${
          checked
            ? "text-[#596276]"
            : "text-[#969eae]"
        }`}
      >
        {label}
      </span>

    </div>
  );
}