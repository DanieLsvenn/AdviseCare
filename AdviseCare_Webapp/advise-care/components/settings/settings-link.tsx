"use client";

import type { ReactNode } from "react";
import { useSearchParams } from "next/navigation";
import { Link, usePathname } from "@/i18n/navigation";
import { rememberSettingsReturn } from "./settings-return";

/** Opens the Settings page and remembers the page it was opened from. */
export function SettingsLink({
  className,
  label,
  children,
}: {
  className?: string;
  label: string;
  children: ReactNode;
}) {
  const pathname = usePathname();
  const searchParams = useSearchParams();

  return (
    <Link
      aria-label={label}
      title={label}
      className={className}
      href="/settings"
      onClick={() => {
        const query = searchParams.toString();
        rememberSettingsReturn(query ? `${pathname}?${query}` : pathname);
      }}
    >
      {children}
    </Link>
  );
}
