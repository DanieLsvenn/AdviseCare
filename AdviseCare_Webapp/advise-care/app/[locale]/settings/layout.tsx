import type { ReactNode } from "react";
import { SettingsShell } from "@/components/settings/settings-shell";
import { getInitials, requireUser } from "@/lib/auth";
import { landingPathForRoles } from "@/lib/roles";

export const dynamic = "force-dynamic";

export default async function SettingsLayout({
  children,
  params,
}: {
  children: ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const user = await requireUser(locale);
  return (
    <SettingsShell
      homeHref={landingPathForRoles(user.roles)}
      accountName={user.fullName}
      accountEmail={user.email}
      accountInitials={getInitials(user.fullName)}
    >
      {children}
    </SettingsShell>
  );
}
