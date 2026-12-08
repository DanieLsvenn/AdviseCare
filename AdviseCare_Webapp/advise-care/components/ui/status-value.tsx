import { useTranslations } from "next-intl";
import { cn } from "@/lib/cn";
import type { StatusTone } from "@/lib/types";
import { QUIET_STATES, humanize, stageFields, statusKey, statusTone } from "@/lib/status";

/**
 * A domain status (case stage, priority, consent state…) written the way a
 * teacher marks the contact book: the word itself, in the ink of its meaning,
 * with no badge around it. A case stage also carries a short ruled track that
 * shows how far along the case is. The label is always there, so the colour is
 * never the only signal. Unknown values still get a readable label.
 */
const toneText: Record<StatusTone, string> = {
  ontrack: "text-status-ontrack-text",
  attention: "text-status-attention-text",
  urgent: "text-status-urgent-text",
  referral: "text-status-referral-text",
  sealed: "text-text-muted",
  info: "text-text",
};

/** The case pipeline; "referred" is a detour shown on the step the case left from (as in CaseProgress). */
const PIPELINE = ["pending", "assigned", "contacted", "followup", "closed"];

export function StatusValue({
  value,
  field,
  size = "md",
  emphasize,
  label: labelOverride,
  track = true,
}: {
  value: string;
  /** A screen-specific wording for the value (the tone still follows the value). */
  label?: string;
  field?: string;
  size?: "sm" | "md";
  /** Show the mark even for an expected state (e.g. a record's header). */
  emphasize?: boolean;
  /** Draw the stage track; off where the full CaseProgress already sits beside the label. */
  track?: boolean;
}) {
  const t = useTranslations("ui.status");
  const key = statusKey(value);
  const label = labelOverride ?? (t.has(key) ? t(key) : humanize(value));
  if (!emphasize && QUIET_STATES.has(key)) {
    return <span className="whitespace-nowrap text-[0.8125rem] text-text-faint">{label}</span>;
  }
  const tone = statusTone(value) ?? "sealed";
  const isStage = field ? stageFields.has(field) : false;
  const textSize = size === "sm" ? "text-[0.8125rem]" : "text-sm";

  if (isStage) {
    const referred = key === "referred";
    const closed = key === "closed";
    const index = referred ? 1 : PIPELINE.indexOf(key);
    return (
      <span className={cn("inline-flex flex-none items-center gap-2 whitespace-nowrap", textSize)}>
        {track && index >= 0 ? (
          <span aria-hidden className="grid w-9 shrink-0 grid-cols-5 gap-0.5">
            {PIPELINE.map((step, stepIndex) => (
              <span
                key={step}
                className={cn(
                  "h-1 rounded-[1px]",
                  stepIndex > index && !closed
                    ? "bg-rule"
                    : closed
                      ? "bg-text-faint"
                      : stepIndex === index
                        ? referred
                          ? "bg-status-referral-text"
                          : key === "pending"
                            ? "bg-status-attention-text"
                            : "bg-ink"
                        : "bg-ink",
                )}
              />
            ))}
          </span>
        ) : null}
        <span className={cn("font-medium", closed ? "text-text-muted" : toneText[tone])}>{label}</span>
      </span>
    );
  }

  // Only what needs attention is set in a heavier ink; an ordinary value reads as plain text.
  const strong = tone === "urgent" || tone === "attention" || tone === "referral";
  return (
    <span
      className={cn(
        "inline-flex flex-none items-center whitespace-nowrap",
        textSize,
        strong ? "font-semibold" : "font-medium",
        toneText[tone],
      )}
    >
      {label}
    </span>
  );
}
