"use client";

import { useCallback, useEffect, useState } from "react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { clientApiGet, clientApiRequest } from "@/lib/client-api";
import { ApiError } from "@/lib/api-contract";
import { daysSince, formatDateTime } from "@/lib/format";
import {
  byDate,
  isAwaitingStudent,
  listOf,
  signerRole,
  type SignerRole,
  toCase,
  toHistory,
  unwrap,
  type CaseRecord,
  type StageHistoryRecord,
} from "@/components/case/case-api";
import { CaseMessages } from "@/components/case/case-messages";
import { CaseMeetups } from "@/components/case/case-meetups";
import { CaseSharedData } from "@/components/case/case-shared-data";
import { CaseProgress } from "@/components/case/case-progress";
import { CaseInvitation } from "@/components/student/case-invitation";
import { StudentCaseFeedback } from "@/components/case/case-feedback";
import { Avatar } from "@/components/ui/avatar";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { Ledger } from "@/components/ui/ledger";
import { Notice } from "@/components/ui/notice";
import { EmptyState, ErrorState, SkeletonRows } from "@/components/ui/states";
import { StatusValue } from "@/components/ui/status-value";
import { getInitials } from "@/lib/initials";
import { useConfirm } from "@/components/ui/confirm-dialog";

/**
 * A student's own case: where it stands, who is looking after it and how to
 * reach them, what they asked, and the signed history of every step.
 * Case notes are staff-only (SRS) and never shown here.
 */
export function StudentCase({ caseId }: { caseId: string }) {
  const t = useTranslations("ui");
  const tw = useTranslations("workspace");
  const [record, setRecord] = useState<CaseRecord | null>(null);
  const [history, setHistory] = useState<StageHistoryRecord[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notFound, setNotFound] = useState(false);
  const [askingForPerson, setAskingForPerson] = useState(false);
  const [personRequestError, setPersonRequestError] = useState("");
  const [closingCase, setClosingCase] = useState(false);
  const [closeError, setCloseError] = useState("");
  const { confirm, element: confirmElement } = useConfirm();

  const load = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const [casePayload, historyPayload] = await Promise.all([
        clientApiGet<unknown>(`Cases/${encodeURIComponent(caseId)}`),
        clientApiGet<unknown>("CaseStageHistories/search", { query: { caseId } }),
      ]);
      const data = unwrap(casePayload);
      setRecord(data ? toCase(data) : null);
      setHistory(byDate(listOf(historyPayload).map(toHistory), (item) => item.changedAt));
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 404) setNotFound(true);
      else setError(tw("apiErrorNetwork"));
    } finally {
      setLoading(false);
    }
  }, [caseId, tw]);

  useEffect(() => {
    const timer = window.setTimeout(() => void load(), 0);
    return () => window.clearTimeout(timer);
  }, [load]);

  const back = (
    <Link href="/me/cases" className="inline-flex items-center gap-1 text-sm font-semibold text-ink hover:underline">
      <Icon name="arrow_back" className="text-[18px]" />
      {t("case.backToRequests")}
    </Link>
  );

  async function closeCase() {
    const accepted = await confirm({
      title: t("case.closeConfirmTitle"),
      body: t("case.closeConfirmBody"),
      confirmLabel: t("case.closeCase"),
      cancelLabel: t("cancel"),
      destructive: true,
      icon: "lock",
    });
    if (!accepted) return;

    setClosingCase(true);
    setCloseError("");
    try {
      await clientApiRequest(`Cases/${encodeURIComponent(caseId)}/close`, {
        method: "PUT",
        redirectOnUnauthorized: true,
      });
      await load();
    } catch (cause) {
      setCloseError(
        cause instanceof ApiError && cause.status < 500 && cause.message
          ? cause.message
          : tw("apiErrorNetwork"),
      );
    } finally {
      setClosingCase(false);
    }
  }

  if (loading) {
    return (
      <div className="flex flex-col gap-space-lg">
        {back}
        <div className="rounded-lg border border-rule bg-paper">
          <SkeletonRows rows={4} columns={3} label={tw("loading")} />
        </div>
      </div>
    );
  }
  if (notFound || !record) {
    return (
      <div className="flex flex-col gap-space-lg">
        {back}
        <div className="rounded-lg border border-rule bg-paper">
          {error ? (
            <ErrorState title={error} action={<Button size="sm" variant="secondary" onClick={() => void load()}>{t("retry")}</Button>} />
          ) : (
            <EmptyState icon="search_off" title={t("case.notFoundTitle")}>
              {t("case.notFoundBody")}
            </EmptyState>
          )}
        </div>
      </div>
    );
  }

  const matched = Boolean(record.advisorName);
  const awaiting = isAwaitingStudent(record);
  const openedForStudent = Boolean(record.openedBy) && record.openedBy !== record.studentId;

  return (
    <div className="flex flex-col gap-space-lg">
      {back}

      {awaiting ? <CaseInvitation record={record} onAnswered={() => void load()} /> : null}

      {record.isAiHandled && record.status !== "closed" ? (
        <Notice tone="ontrack" icon="smart_toy" title={t("case.aiHandlingTitle")}>
          <div className="flex flex-wrap items-center justify-between gap-space-md">
            <p>{t("case.aiHandlingBody")}</p>
            <Button
              variant="secondary"
              size="sm"
              loading={askingForPerson}
              disabled={askingForPerson}
              onClick={() => {
                setAskingForPerson(true);
                setPersonRequestError("");
                void clientApiRequest(`AiCases/${encodeURIComponent(record.caseId)}/ask-for-person`, {
                  method: "PUT",
                  redirectOnUnauthorized: true,
                })
                  .then(() => load())
                  .catch((cause) => {
                    setPersonRequestError(
                      cause instanceof ApiError && cause.status < 500 && cause.message
                        ? cause.message
                        : tw("apiErrorNetwork"),
                    );
                  })
                  .finally(() => setAskingForPerson(false));
              }}
            >
              {t("case.askForPerson")}
            </Button>
          </div>
          {personRequestError ? <p role="alert" className="mt-space-sm text-sm text-red-ink">{personRequestError}</p> : null}
        </Notice>
      ) : null}

      <header className="rounded-lg border border-rule bg-paper p-space-lg">
        <div className="flex flex-wrap items-start justify-between gap-space-md">
          <div className="min-w-0">
            <p className="text-sm text-text-muted">
              {t(`status.${record.supportType.toLowerCase()}`)}
              {record.subjectName ? ` · ${record.subjectCode ? `${record.subjectCode} — ` : ""}${record.subjectName}` : ""}
            </p>
            <h1 className="mt-0.5 text-2xl font-semibold leading-8 text-text">{record.categoryName}</h1>
            <p className="mt-1 text-[0.8125rem] text-text-faint">
              {t.rich("case.sentOn", {
                date: formatDateTime(record.openedAt),
                mono: (chunks) => <span className="font-mono">{chunks}</span>,
              })}
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-space-sm">
            <StatusValue
              field="currentStage" track={false}
              value={record.currentStage}
              label={awaiting ? t("caseInvitation.stage") : undefined}
            />
            {record.status !== "closed" && !awaiting ? (
              <Button
                variant="destructive"
                size="sm"
                icon="lock"
                loading={closingCase}
                disabled={closingCase}
                onClick={() => void closeCase()}
              >
                {t("case.closeCase")}
              </Button>
            ) : null}
          </div>
        </div>
        {closeError ? <p role="alert" className="mt-space-sm text-sm text-red-ink">{closeError}</p> : null}
        <CaseProgress className="mt-space-lg" stage={record.currentStage} />
      </header>

      {record.status === "closed" && record.advisorId && !record.isAiHandled ? (
        <StudentCaseFeedback caseId={record.caseId} advisorName={record.advisorName} />
      ) : null}

      <div className="grid gap-space-lg md:grid-cols-[minmax(0,1fr)_18rem]">
        <section className="rounded-lg border border-rule bg-paper p-space-lg">
          <h2 className="text-base font-semibold text-text">
            {openedForStudent ? t("caseInvitation.whyOpened") : t("case.yourRequest")}
          </h2>
          <p className="mt-space-sm whitespace-pre-line text-[0.9375rem] leading-7 text-text">
            {record.requestReason}
          </p>
        </section>

        <aside className="rounded-lg border border-rule bg-paper p-space-lg">
          <h2 className="text-base font-semibold text-text">{t("case.yourAdvisor")}</h2>
          {matched ? (
            <div className="mt-space-md">
              <div className="flex items-center gap-space-md">
                <Avatar initials={getInitials(record.advisorName)} />
                <div className="min-w-0">
                  <p className="truncate font-semibold text-text">{record.advisorName}</p>
                  {record.advisorEmail ? (
                    <a
                      href={`mailto:${record.advisorEmail}`}
                      className="block truncate text-sm text-ink hover:underline"
                    >
                      {record.advisorEmail}
                    </a>
                  ) : null}
                </div>
              </div>
              <p className="mt-space-md text-[0.8125rem] leading-5 text-text-muted">
                {awaiting ? t("caseInvitation.advisorHint") : t("case.meetHint")}
              </p>
            </div>
          ) : (
            <div className="mt-space-sm">
              <p className="text-sm font-semibold text-text">
                {t("case.waitingFor", { count: daysSince(record.openedAt) ?? 0 })}
              </p>
              <p className="mt-1 text-sm leading-6 text-text-muted">{t("case.waitingMatch")}</p>
            </div>
          )}
        </aside>
      </div>

      <CaseSharedData record={record} audience="student" />

      <CaseMessages
        caseId={record.caseId}
        viewerId={record.studentId}
        audience="student"
        canWrite={record.status !== "closed" && Boolean(record.advisorId) && !awaiting}
        closed={record.status === "closed"}
        waitingForAdvisor={!record.advisorId}
        awaitingStudent={awaiting}
        aiHandled={record.isAiHandled}
        onSent={() => load()}
      />

      <CaseMeetups
        caseId={record.caseId}
        viewerId={record.studentId}
        audience="student"
        isParticipant={Boolean(record.advisorId) && !awaiting}
        stage={record.currentStage}
        closed={record.status === "closed"}
        onCaseChanged={() => void load()}
      />

      <section className="rounded-lg border border-rule bg-paper p-space-lg">
        <h2 className="mb-space-md text-base font-semibold text-text">{t("case.history")}</h2>
        {history.length ? (
          <Ledger
            labels={{
              date: t("ledger.date"),
              entry: t("ledger.entry"),
              signature: t("ledger.signature"),
              unsigned: t("ledger.unsigned"),
            }}
            entries={history.map((item) => ({
              id: item.caseStageHistoryId || `${item.changedAt}-${item.toStage}`,
              at: item.changedAt,
              title:
                item.fromStage === item.toStage
                  ? t(`case.event.${item.toStage === "pending" ? (openedForStudent ? "openedForYou" : "opened") : "updated"}`)
                  : t("case.event.moved", {
                      to: t(`status.${item.toStage.toLowerCase()}`),
                    }),
              body: item.reason,
              signed: true,
              signer: {
                name: item.changedByName,
                role: roleLabel(signerRole(item, record, "student"), t),
              },
            }))}
          />
        ) : (
          <p className="text-sm text-text-muted">{t("case.noHistory")}</p>
        )}
      </section>
      {confirmElement}
    </div>
  );
}

function roleLabel(
  role: SignerRole,
  t: ReturnType<typeof useTranslations<"ui">>,
): string | undefined {
  return role ? t(`signer.${role}`) : undefined;
}
