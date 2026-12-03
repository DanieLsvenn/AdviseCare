import type { ReactNode } from "react";
import { getTranslations } from "next-intl/server";
import { Avatar } from "@/components/ui/avatar";
import { LanguageSwitcher } from "@/components/ui/language-switcher";
import { SignOutButton } from "@/components/auth/sign-out-button";
import { BrandMark } from "@/components/layout/brand";
import { SettingsBackLink } from "./settings-back-link";
import { SettingsNav, type SettingsNavItem } from "./settings-nav";

/**
 * Settings is a page of its own, not a screen inside a workspace: no blue
 * cover, one plain bar with the way back, the sections down the left and the
 * chosen section on the right.
 */
export async function SettingsShell({
  homeHref,
  accountName,
  accountEmail,
  accountInitials,
  children,
}: {
  homeHref: string;
  accountName: string;
  accountEmail?: string;
  accountInitials: string;
  children: ReactNode;
}) {
  const t = await getTranslations("common");
  const items: SettingsNavItem[] = [
    { href: "/settings/profile", label: t("settingsProfile"), icon: "person" },
    { href: "/settings/security", label: t("settingsSecurity"), icon: "lock" },
    { href: "/settings/notifications", label: t("notifications"), icon: "notifications" },
  ];

  return (
    <div className="flex min-h-screen flex-col bg-paper">
      <a
        href="#main"
        className="sr-only z-[60] rounded-md bg-paper px-3 py-2 text-sm font-semibold text-ink shadow-popover focus:not-sr-only focus:fixed focus:left-3 focus:top-3"
      >
        {t("skipToContent")}
      </a>
      <header className="sticky top-0 z-30 border-b border-rule bg-paper/95 backdrop-blur-sm">
        <div className="mx-auto flex h-14 w-full max-w-[72rem] items-center gap-space-md px-gutter-mobile lg:px-gutter-desktop">
          <SettingsBackLink homeHref={homeHref} label={t("backToApp")} />
          <span aria-hidden className="hidden h-6 w-px bg-rule sm:block" />
          <span className="hidden items-center gap-2 text-sm font-semibold text-text sm:flex">
            <BrandMark className="size-6 text-ink" />
            AdviseCare
          </span>
          <LanguageSwitcher className="ml-auto" />
        </div>
      </header>

      <div className="mx-auto flex w-full max-w-[72rem] flex-1 flex-col gap-space-lg px-gutter-mobile py-space-xl lg:flex-row lg:gap-space-2xl lg:px-gutter-desktop">
        <aside className="flex shrink-0 flex-col gap-space-lg lg:sticky lg:top-[5.5rem] lg:w-60 lg:self-start">
          <h1 className="text-2xl font-semibold leading-8 tracking-[-0.01em] text-text">
            {t("settingsTitle")}
          </h1>
          <SettingsNav items={items} label={t("settingsTitle")} />
          <div className="hidden items-center gap-2.5 border-t border-rule pt-space-md lg:flex">
            <Avatar initials={accountInitials} />
            <div className="min-w-0 flex-1 leading-tight">
              <p className="truncate text-sm font-semibold text-text">{accountName}</p>
              {accountEmail ? (
                <p className="truncate text-[0.75rem] text-text-faint">{accountEmail}</p>
              ) : null}
            </div>
            <SignOutButton compact />
          </div>
        </aside>

        <main id="main" tabIndex={-1} className="flex min-w-0 flex-1 flex-col gap-space-lg outline-none">
          {children}
        </main>
      </div>
    </div>
  );
}
