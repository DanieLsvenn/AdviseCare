"use client";

import { useState } from "react";
import { useTranslations } from "next-intl";
import { clientApiRequest } from "@/lib/client-api";
import { ApiError, type ApiBody } from "@/lib/api-contract";
import type { CaseRecord } from "@/components/case/case-api";
import { Button } from "@/components/ui/button";
import { Notice } from "@/components/ui/notice";
import { useConfirm } from "@/components/ui/confirm-dialog";
import { usePrompt } from "@/components/ui/prompt-dialog";

/**
 * An advisor opened this case for the student: it only starts once the
 * student accepts it. Until then the advisor cannot read the student's data
 * through the case or write to them. Declining closes it for good.
 */
export function CaseInvitation({ record, onAnswered }: { record: CaseRecord; onAnswered: () => void }) {
  const t = useTranslations("ui.caseInvitation");
  const tw = useTranslations("workspace");
  const { confirm, element: confirmDialog } = useConfirm();
  const { prompt, element: promptDialog } = usePrompt();
  const [busy, setBusy] = useState<"accept" | "decline" | null>(null);
  const [error, setError] = useState("");

  async function send(action: "accept" | "decline", body: ApiBody) {
    setBusy(action);
    setError("");
    try {
      await clientApiRequest(`Cases/${encodeURIComponent(record.caseId)}/${action}`, {
        method: "PUT",
        body,
        redirectOnUnauthorized: true,
      });
      onAnswered();
    } catch (cause) {
      setError(cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : tw("apiErrorNetwork"));
    } finally {
      setBusy(null);
    }
  }

  async function accept() {
    const ok = await confirm({
      title: t("acceptTitle"),
      body: t("acceptBody", { advisor: record.advisorName }),
      confirmLabel: t("accept"),
      cancelLabel: t("cancel"),
      icon: "how_to_reg",
    });
    if (ok) await send("accept", { sharedAttributes: [] });
  }

  async function decline() {
    const reason = await prompt({
      title: t("declineTitle"),
      body: t("declineBody", { advisor: record.advisorName }),
      label: t("declineReason"),
      hint: t("declineReasonHint"),
      maxLength: 1000,
      confirmLabel: t("decline"),
      cancelLabel: t("cancel"),
      destructive: true,
      icon: "block",
    });
    if (reason !== null) await send("decline", { reason });
  }

  return (
    <Notice
      tone="attention"
      icon="mark_email_unread"
      title={t("title", { advisor: record.advisorName })}
      actions={
        <div className="flex flex-wrap gap-space-sm">
          <Button size="sm" icon="check" loading={busy === "accept"} disabled={busy !== null} onClick={() => void accept()}>
            {t("accept")}
          </Button>
          <Button size="sm" variant="secondary" icon="close" loading={busy === "decline"} disabled={busy !== null} onClick={() => void decline()}>
            {t("decline")}
          </Button>
        </div>
      }
    >
      <p>{t("body")}</p>
      {error ? <p role="alert" className="mt-space-sm text-sm text-red-ink">{error}</p> : null}
      {confirmDialog}
      {promptDialog}
    </Notice>
  );
}
