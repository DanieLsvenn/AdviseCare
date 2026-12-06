"use client";

import { useEffect, useId, useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { ButtonLink } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { cn } from "@/lib/cn";

export interface ConsentRequestTarget {
  studentId: string;
  /** The attribute to tick in the form; left out to choose there. */
  dataAttributeId?: string;
  /** Several attributes to tick at once (the advisor ticked them on the case page). */
  dataAttributeIds?: string[];
  /** The purpose to ask under (e.g. the case category's purpose); left out to take the first that covers the attribute. */
  purposeId?: string;
  /** The case the advisor came from, for the way back. */
  caseId?: string;
}

/** The advisor's consent request form, with the student (and attribute, purpose, case) filled in. */
export function consentRequestHref(target: ConsentRequestTarget): string {
  const query = new URLSearchParams({ studentId: target.studentId });
  if (target.dataAttributeId) query.set("attributeId", target.dataAttributeId);
  if (target.dataAttributeIds?.length) query.set("attributeIds", target.dataAttributeIds.join(","));
  if (target.purposeId) query.set("purposeId", target.purposeId);
  if (target.caseId) query.set("caseId", target.caseId);
  return `/advisor/consent-requests?${query.toString()}`;
}

/** "Request consent": opens the consent request form for this student. */
export function RequestConsentButton({
  target,
  size = "sm",
  variant = "primary",
  label,
}: {
  target: ConsentRequestTarget;
  size?: "sm" | "md";
  variant?: "primary" | "secondary";
  label?: string;
}) {
  const t = useTranslations("ui.notShared");
  return (
    <ButtonLink href={consentRequestHref(target)} size={size} variant={variant} icon="rule">
      {label ?? t("requestConsent")}
    </ButtonLink>
  );
}

/**
 * A "Not shared" value the advisor can click: a small panel opens under it
 * with a "Request consent" button that goes to the consent request form with
 * this student and this data attribute filled in.
 */
export function NotSharedValue({
  label,
  target,
  className,
}: {
  label: string;
  target: ConsentRequestTarget;
  className?: string;
}) {
  const t = useTranslations("ui.notShared");
  const [open, setOpen] = useState(false);
  const panelId = useId();
  const rootRef = useRef<HTMLSpanElement>(null);

  // A click anywhere else, or Escape, closes the panel
  useEffect(() => {
    if (!open) return;
    const onPointer = (event: PointerEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") setOpen(false);
    };
    document.addEventListener("pointerdown", onPointer);
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("pointerdown", onPointer);
      document.removeEventListener("keydown", onKey);
    };
  }, [open]);

  return (
    <span ref={rootRef} className={cn("relative inline-block", className)}>
      <button
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        title={t("clickHint")}
        onClick={() => setOpen(!open)}
        className="inline-flex items-center gap-1 rounded-sm text-text-faint underline decoration-dotted underline-offset-4 hover:text-ink focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ink/30"
      >
        <Icon name="lock" className="text-[15px]" />
        {label}
      </button>
      {open ? (
        <span
          id={panelId}
          role="dialog"
          aria-label={t("panelTitle")}
          className="absolute right-0 z-30 mt-1 flex w-64 flex-col gap-space-sm rounded-md border border-rule-strong bg-paper p-space-md text-left font-sans shadow-lg"
        >
          <span className="text-[0.8125rem] leading-5 text-text-muted">{t("panelBody")}</span>
          <RequestConsentButton target={target} />
        </span>
      ) : null}
    </span>
  );
}
