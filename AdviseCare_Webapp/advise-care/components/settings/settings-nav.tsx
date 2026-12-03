"use client";

import { cn } from "@/lib/cn";
import { Link, usePathname } from "@/i18n/navigation";
import { Icon } from "@/components/ui/icon";

export interface SettingsNavItem {
  href: string;
  label: string;
  icon: string;
}

/** Section list of the Settings page: a column on desktop, a scrollable row on phones. */
export function SettingsNav({ items, label }: { items: SettingsNavItem[]; label: string }) {
  const pathname = usePathname();

  return (
    <nav
      aria-label={label}
      className="-mx-gutter-mobile flex gap-1 overflow-x-auto px-gutter-mobile [scrollbar-width:none] lg:mx-0 lg:flex-col lg:overflow-visible lg:px-0"
    >
      {items.map((item) => {
        const isActive = pathname === item.href || pathname.startsWith(`${item.href}/`);
        return (
          <Link
            key={item.href}
            href={item.href}
            aria-current={isActive ? "page" : undefined}
            className={cn(
              "flex min-h-9 shrink-0 items-center gap-2.5 whitespace-nowrap rounded-md px-3 py-1.5 text-[0.9375rem] transition-colors duration-150",
              isActive
                ? "bg-ink-wash font-semibold text-ink"
                : "text-text-muted hover:bg-paper-tint hover:text-text",
            )}
          >
            <Icon name={item.icon} filled={isActive} className="text-[20px]" />
            {item.label}
          </Link>
        );
      })}
    </nav>
  );
}
