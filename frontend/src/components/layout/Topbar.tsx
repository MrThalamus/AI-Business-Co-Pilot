"use client";

import { Bell, Menu, Plus, Search } from "lucide-react";
import Link from "next/link";
import { usePathname } from "next/navigation";

const titles: Record<string, string> = {
  "/overview": "Overview",
  "/inbox": "Unified Inbox",
  "/comments": "Comments",
  "/marketing": "Product Marketing",
  "/negotiations": "Negotiations",
  "/products": "Products",
  "/restock": "Restock",
  "/analytics": "Analytics",
  "/approvals": "Approvals",
  "/settings": "Settings",
};

export default function Topbar({ title }: { title?: string }) {
  const pathname = usePathname();
  const resolvedTitle = title ?? titles[pathname] ?? "SalesPilot";

  return (
    <header className="sticky top-0 z-30 flex h-[76px] items-center border-b border-[#e7e9f0] bg-white/95 px-5 backdrop-blur lg:px-8">
      <button className="mr-3 rounded-lg p-2 text-[#687286] hover:bg-[#f5f6fa] lg:hidden" aria-label="Open navigation">
        <Menu size={20} />
      </button>

      <div className="min-w-0 flex-1">
        <h1 className="truncate text-[19px] font-bold tracking-tight text-[#171b2c]">{resolvedTitle}</h1>
        <p className="mt-0.5 hidden text-xs text-[#8a92a4] sm:block">
          {pathname === "/overview" ? "Here&apos;s what needs your attention today." : "Manage your business operations with AI support."}
        </p>
      </div>

      <div className="hidden items-center gap-2 rounded-xl border border-[#e7e9f0] bg-[#fafbfc] px-3 py-2 md:flex">
        <Search size={15} className="text-[#9aa1b1]" />
        <input placeholder="Search anything..." className="w-36 bg-transparent text-xs outline-none placeholder:text-[#a1a8b7]" />
        <kbd className="rounded border border-[#e1e4eb] bg-white px-1.5 py-0.5 text-[9px] text-[#9ca3b3]">⌘ K</kbd>
      </div>

      <button className="relative ml-3 rounded-xl p-2.5 text-[#697386] hover:bg-[#f5f6fa]" aria-label="Notifications">
        <Bell size={18} />
        <span className="absolute right-2 top-2 h-1.5 w-1.5 rounded-full bg-[#ef6262]" />
      </button>

      <Link
        href="/marketing"
        className="ml-2 hidden items-center gap-2 rounded-xl bg-[#5b5ce2] px-3.5 py-2.5 text-xs font-semibold text-white shadow-sm hover:bg-[#4f51d8] sm:flex"
      >
        <Plus size={15} /> New product
      </Link>

      <button className="ml-3 grid h-9 w-9 place-items-center rounded-full bg-[#e9eaff] text-xs font-bold text-[#5153d8]" aria-label="Account">
        RA
      </button>
    </header>
  );
}
