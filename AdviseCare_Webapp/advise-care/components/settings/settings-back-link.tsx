"use client";

import { Link, useRouter } from "@/i18n/navigation";
import { Icon } from "@/components/ui/icon";
import { readSettingsReturn } from "./settings-return";

/** "← Back": to the page Settings was opened from, else the workspace home. */
export function SettingsBackLink({ homeHref, label }: { homeHref: string; label: string }) {
  const router = useRouter();

  return (
    <Link
      href={homeHref}
      onClick={(event) => {
        const back = readSettingsReturn();
        if (!back || event.metaKey || event.ctrlKey || event.shiftKey) return;
        event.preventDefault();
        router.push(back);
      }}
      className="inline-flex h-9 items-center gap-1.5 rounded-md px-2 text-sm font-semibold text-text-muted transition-colors hover:bg-ink-wash hover:text-text"
    >
      <Icon name="arrow_back" className="text-[20px]" />
      {label}
    </Link>
  );
}
