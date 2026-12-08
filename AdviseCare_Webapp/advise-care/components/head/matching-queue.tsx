"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useTranslations } from "next-intl";
import { ApiError, isRecord } from "@/lib/api-contract";
import { clientApiGet, clientApiRequest } from "@/lib/client-api";
import { cn } from "@/lib/cn";
import { moveRowFocus } from "@/lib/keyboard";
import { daysSince, formatDateTime } from "@/lib/format";
import { listOf, str, toCase, unwrap, type CaseRecord } from "@/components/case/case-api";
import { CaseMessages } from "@/components/case/case-messages";
import { Avatar } from "@/components/ui/avatar";
import { Button } from "@/components/ui/button";
import { useConfirm } from "@/components/ui/confirm-dialog";
import { controlClass } from "@/components/ui/field";
import { Drawer } from "@/components/ui/drawer";
import { Icon } from "@/components/ui/icon";
import { Notice } from "@/components/ui/notice";
import { PageHeader } from "@/components/ui/page-header";
import { Pager, usePaged } from "@/components/ui/pager";
import { EmptyState, ErrorState, SkeletonRows } from "@/components/ui/states";
import { StatusValue } from "@/components/ui/status-value";
import { getInitials } from "@/lib/initials";
import { RequestsButton, TakeOnRequestsDrawer, type TakeOnTarget } from "@/components/head/take-on-requests-drawer";

const SEVERITIES = ["low", "moderate", "high", "critical"];
const PRIORITIES = ["low", "medium", "high", "urgent"];

interface Suggestion {
  advisorId: string;
  fullName: string;
  email: string;
  facultyName: string;
  specialisedSubjectCodes: string[];
  isSubjectSpecialist: boolean;
  isGeneralAdvisor: boolean;
  isSameFaculty: boolean;
  isFamiliarAdvisor: boolean;
  openCaseCount: number;
  matchReasons: string[];
}

interface AiSuitabilityRule {
  name: string;
  passed: boolean;
}

interface AiHandledCase {
  caseId: string;
  studentName: string;
  categoryName: string;
  requestReason: string;
  openedAt: string;
}

/** A request waiting this many days or more is overdue (PRODUCT: no request waits unseen). */
const OVERDUE_DAYS = 2;

/**
 * Programme Head's main screen (SRS "Match cases to advisors"): the queue of
 * unassigned requests on the left, oldest and most urgent first; the chosen
 * request and the API's suggested advisors on the right, each with why they
 * fit and how many open cases they already hold. Assigning is one click and
 * a confirmation.
 */
export function MatchingQueue() {
  const t = useTranslations("ui.matching");
  const tu = useTranslations("ui");
  const tw = useTranslations("workspace");
  const { confirm, element: confirmDialog } = useConfirm();
  const [queue, setQueue] = useState<CaseRecord[]>([]);
  const pagedQueue = usePaged(queue, 15);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [suggestions, setSuggestions] = useState<Suggestion[]>([]);
  const [suggestionsLoading, setSuggestionsLoading] = useState(false);
  const [suggestionsError, setSuggestionsError] = useState("");
  const noteRef = useRef("");
  const [assigning, setAssigning] = useState<string | null>(null);
  const [done, setDone] = useState<{ student: string; advisor: string } | null>(null);
  const [assignError, setAssignError] = useState("");
  const [requestsTarget, setRequestsTarget] = useState<TakeOnTarget | null>(null);
  const [ratingError, setRatingError] = useState("");
  const [savingRating, setSavingRating] = useState<"severity" | "priority" | null>(null);
  const [aiSuitability, setAiSuitability] = useState<{ isSuitable: boolean; rules: AiSuitabilityRule[] } | null>(null);
  const [aiSuitabilityLoading, setAiSuitabilityLoading] = useState(false);
  const [aiSuitabilityError, setAiSuitabilityError] = useState("");
  // Bumped after the severity or priority is saved: the suitability rules depend on them, so the panel is checked again
  const [aiSuitabilityVersion, setAiSuitabilityVersion] = useState(0);
  const [aiAssigning, setAiAssigning] = useState(false);
  const [aiAssignError, setAiAssignError] = useState("");
  const [aiAssignedNotice, setAiAssignedNotice] = useState("");
  const aiNoteRef = useRef("");
  const [aiCases, setAiCases] = useState<AiHandledCase[]>([]);
  const [aiCasesLoading, setAiCasesLoading] = useState(true);
  const [aiCasesError, setAiCasesError] = useState("");
  const [returningAiCase, setReturningAiCase] = useState<string | null>(null);
  const [returnAiError, setReturnAiError] = useState("");
  const returnReasonRef = useRef("");
  const [reviewingAiCase, setReviewingAiCase] = useState<AiHandledCase | null>(null);
  const [closingAiCase, setClosingAiCase] = useState<string | null>(null);
  const [closeAiError, setCloseAiError] = useState("");
  const closeReasonRef = useRef("");

  const loadQueue = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const payload = await clientApiGet<unknown>("Cases/matching-queue");
      // The API orders the queue: severity (not rated right after critical), then priority, then oldest
      const items = listOf(payload).map(toCase);
      setQueue(items);
      setSelectedId((current) =>
        current && items.some((item) => item.caseId === current) ? current : (items[0]?.caseId ?? null),
      );
    } catch {
      setError(tw("apiErrorNetwork"));
    } finally {
      setLoading(false);
    }
  }, [tw]);

  const loadAiCases = useCallback(async () => {
    setAiCasesLoading(true);
    setAiCasesError("");
    try {
      const payload = await clientApiGet<unknown>("AiCases");
      setAiCases(
        listOf(payload).map((item) => ({
          caseId: str(item.caseId),
          studentName: str(item.studentFullName),
          categoryName: str(item.categoryName),
          requestReason: str(item.requestReason),
          openedAt: str(item.openedAt),
        })),
      );
    } catch {
      setAiCasesError(tw("apiErrorNetwork"));
    } finally {
      setAiCasesLoading(false);
    }
  }, [tw]);

  useEffect(() => {
    const timer = window.setTimeout(() => void loadQueue(), 0);
    return () => window.clearTimeout(timer);
  }, [loadQueue]);

  useEffect(() => {
    const timer = window.setTimeout(() => void loadAiCases(), 0);
    return () => window.clearTimeout(timer);
  }, [loadAiCases]);

  useEffect(() => {
    if (!selectedId) return;
    let active = true;
    const timer = window.setTimeout(() => {
      setAiSuitabilityLoading(true);
      setAiSuitabilityError("");
      setAiSuitability(null);
      clientApiGet<unknown>(`AiCases/${encodeURIComponent(selectedId)}/suitability`)
        .then((payload) => {
          if (!active) return;
          const result = unwrap(payload);
          setAiSuitability({
            isSuitable: result?.isSuitable === true,
            rules: listOf(result?.rules).map((rule) => ({
              name: str(rule.name),
              passed: rule.passed === true,
            })),
          });
        })
        .catch(() => {
          if (active) setAiSuitabilityError(tw("apiErrorNetwork"));
        })
        .finally(() => {
          if (active) setAiSuitabilityLoading(false);
        });
    }, 0);
    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [selectedId, aiSuitabilityVersion, tw]);

  useEffect(() => {
    if (!selectedId) return;
    let active = true;
    const timer = window.setTimeout(() => {
      setSuggestionsLoading(true);
      setSuggestionsError("");
      setAssignError("");
      clientApiGet<unknown>(`Cases/${encodeURIComponent(selectedId)}/suggested-advisors`)
        .then((payload) => {
          if (!active) return;
          setSuggestions(
            listOf(payload).map((record) => ({
              advisorId: str(record.advisorId),
              fullName: str(record.fullName),
              email: str(record.email),
              facultyName: str(record.facultyName),
              specialisedSubjectCodes: Array.isArray(record.specialisedSubjectCodes)
                ? record.specialisedSubjectCodes.map(str)
                : [],
              isSubjectSpecialist: record.isSubjectSpecialist === true,
              isGeneralAdvisor: record.isGeneralAdvisor === true,
              isSameFaculty: record.isSameFaculty === true,
              isFamiliarAdvisor: record.isFamiliarAdvisor === true,
              openCaseCount: typeof record.openCaseCount === "number" ? record.openCaseCount : 0,
              matchReasons: Array.isArray(record.matchReasons) ? record.matchReasons.map(str) : [],
            })),
          );
        })
        .catch(() => {
          if (active) setSuggestionsError(tw("apiErrorNetwork"));
        })
        .finally(() => {
          if (active) setSuggestionsLoading(false);
        });
    }, 0);
    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [selectedId, tw]);

  const selected = queue.find((item) => item.caseId === selectedId) ?? null;
  const oldestDays = useMemo(
    () => queue.reduce((max, item) => Math.max(max, daysSince(item.openedAt) ?? 0), 0),
    [queue],
  );
  const overdueCount = queue.filter((item) => (daysSince(item.openedAt) ?? 0) >= OVERDUE_DAYS).length;
  const maxLoad = Math.max(1, ...suggestions.map((item) => item.openCaseCount));

  /** The Programme Head rates the case's severity or changes its priority straight from the queue. */
  async function saveRating(kind: "severity" | "priority", value: string) {
    if (!selected || !value || value === selected[kind]) return;
    setSavingRating(kind);
    setRatingError("");
    try {
      await clientApiRequest(`Cases/${encodeURIComponent(selected.caseId)}/${kind}`, {
        method: "PUT",
        body: { [kind]: value },
      });
      await loadQueue();
      setAiSuitabilityVersion((version) => version + 1);
    } catch (cause) {
      setRatingError(
        cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : tw("apiErrorNetwork"),
      );
    } finally {
      setSavingRating(null);
    }
  }

  /** On a phone the detail is below the queue: take the user there. */
  function selectRequest(caseId: string) {
    setSelectedId(caseId);
    if (window.matchMedia("(max-width: 1023px)").matches) {
      window.requestAnimationFrame(() => {
        const heading = document.getElementById("request-heading");
        heading?.scrollIntoView({ behavior: "smooth", block: "start" });
        heading?.focus({ preventScroll: true });
      });
    }
  }

  async function assign(suggestion: Suggestion) {
    if (!selected) return;
    noteRef.current = "";
    const ok = await confirm({
      title: t("confirmTitle", { advisor: suggestion.fullName }),
      body: (
        <>
          <p>{t("confirmBody", { student: selected.studentName })}</p>
          <AssignNote
            label={t("note")}
            placeholder={t("notePlaceholder")}
            hint={t("noteHint")}
            onChange={(value) => {
              noteRef.current = value;
            }}
          />
        </>
      ),
      confirmLabel: t("assign"),
      cancelLabel: tu("cancel"),
      icon: "how_to_reg",
    });
    if (!ok) return;
    setAssigning(suggestion.advisorId);
    setAssignError("");
    try {
      const response = await clientApiRequest<unknown>(
        `Cases/${encodeURIComponent(selected.caseId)}/assign`,
        {
          method: "PUT",
          body: {
            advisorId: suggestion.advisorId,
            ...(noteRef.current.trim() ? { reason: noteRef.current.trim() } : {}),
          },
          redirectOnUnauthorized: true,
        },
      );
      if (isRecord(response) && response.isSuccess === false) {
        throw new ApiError({
          message: str(response.message) || tw("actionFailed"),
          status: 400,
          code: "assign_failed",
        });
      }
      setDone({ student: selected.studentName, advisor: suggestion.fullName });
      setQueue((current) => current.filter((item) => item.caseId !== selected.caseId));
      const next = queue.find((item) => item.caseId !== selected.caseId);
      setSelectedId(next?.caseId ?? null);
    } catch (cause) {
      setAssignError(
        cause instanceof ApiError && cause.status < 500 && cause.message
          ? cause.message
          : tw("apiErrorNetwork"),
      );
    } finally {
      setAssigning(null);
    }
  }

  async function assignToAi() {
    if (!selected || !aiSuitability?.isSuitable || aiAssigning) return;
    aiNoteRef.current = "";
    const ok = await confirm({
      title: t("ai.confirmTitle", { student: selected.studentName }),
      body: (
        <>
          <p>{t("ai.confirmBody")}</p>
          <AssignNote
            label={t("ai.note")}
            placeholder={t("ai.notePlaceholder")}
            hint={t("ai.noteHint")}
            maxLength={500}
            onChange={(value) => {
              aiNoteRef.current = value;
            }}
          />
        </>
      ),
      confirmLabel: t("ai.send"),
      cancelLabel: tu("cancel"),
      icon: "smart_toy",
    });
    if (!ok) return;
    setAiAssigning(true);
    setAiAssignError("");
    try {
      await clientApiRequest(`AiCases/${encodeURIComponent(selected.caseId)}/assign`, {
        method: "PUT",
        body: { note: aiNoteRef.current.trim() },
        redirectOnUnauthorized: true,
      });
      setAiAssignedNotice(t("ai.assigned", { student: selected.studentName }));
      await Promise.all([loadQueue(), loadAiCases()]);
    } catch (cause) {
      setAiAssignError(
        cause instanceof ApiError && cause.status < 500 && cause.message
          ? cause.message
          : tw("apiErrorNetwork"),
      );
    } finally {
      setAiAssigning(false);
    }
  }

  async function returnAiCase(item: AiHandledCase) {
    returnReasonRef.current = "";
    const ok = await confirm({
      title: t("ai.returnTitle", { student: item.studentName }),
      body: (
        <>
          <p>{t("ai.returnBody")}</p>
          <AssignNote
            label={t("ai.returnReason")}
            placeholder={t("ai.returnReasonPlaceholder")}
            hint={t("ai.returnReasonHint")}
            maxLength={500}
            onChange={(value) => {
              returnReasonRef.current = value;
            }}
          />
        </>
      ),
      confirmLabel: t("ai.return"),
      cancelLabel: tu("cancel"),
      icon: "person",
    });
    if (!ok) return;
    setReturningAiCase(item.caseId);
    setReturnAiError("");
    try {
      await clientApiRequest(`AiCases/${encodeURIComponent(item.caseId)}/return`, {
        method: "PUT",
        body: { reason: returnReasonRef.current.trim() || t("ai.returnDefaultReason") },
        redirectOnUnauthorized: true,
      });
      setReviewingAiCase(null);
      await Promise.all([loadQueue(), loadAiCases()]);
    } catch (cause) {
      setReturnAiError(
        cause instanceof ApiError && cause.status < 500 && cause.message
          ? cause.message
          : tw("apiErrorNetwork"),
      );
    } finally {
      setReturningAiCase(null);
    }
  }

  async function closeAiCase(item: AiHandledCase) {
    closeReasonRef.current = "";
    const ok = await confirm({
      title: t("ai.closeTitle", { student: item.studentName }),
      body: (
        <>
          <p>{t("ai.closeBody")}</p>
          <AssignNote
            label={t("ai.closeReason")}
            placeholder={t("ai.closeReasonPlaceholder")}
            hint={t("ai.closeReasonHint")}
            maxLength={500}
            onChange={(value) => {
              closeReasonRef.current = value;
            }}
          />
        </>
      ),
      confirmLabel: t("ai.close"),
      cancelLabel: tu("cancel"),
      destructive: true,
      icon: "lock",
    });
    if (!ok) return;

    setClosingAiCase(item.caseId);
    setCloseAiError("");
    try {
      await clientApiRequest(`AiCases/${encodeURIComponent(item.caseId)}/close`, {
        method: "PUT",
        body: { reason: closeReasonRef.current.trim() || t("ai.closeDefaultReason") },
        redirectOnUnauthorized: true,
      });
      setReviewingAiCase(null);
      await Promise.all([loadQueue(), loadAiCases()]);
    } catch (cause) {
      setCloseAiError(
        cause instanceof ApiError && cause.status < 500 && cause.message
          ? cause.message
          : tw("apiErrorNetwork"),
      );
    } finally {
      setClosingAiCase(null);
    }
  }

  return (
    <div className="flex flex-col gap-space-lg">
      <PageHeader
        title={t("title")}
        description={
          loading || error
            ? t("description")
            : queue.length
              ? `${t("finding", { count: queue.length, days: oldestDays })}${overdueCount ? ` ${t("findingOverdue", { count: overdueCount })}` : ""}`
              : t("description")
        }
        actions={
          <Button icon="refresh" variant="secondary" onClick={() => void loadQueue()} disabled={loading}>
            {tw("refresh")}
          </Button>
        }
      />

      {done ? (
        <Notice
          tone="ontrack"
          icon="check_circle"
          title={t("assigned", done)}
          actions={
            <Button size="sm" variant="tertiary" onClick={() => setDone(null)} aria-label={tu("close")} icon="close" />
          }
        >
          {t("assignedBody")}
        </Notice>
      ) : null}
      {aiAssignedNotice ? (
        <Notice
          tone="ontrack"
          icon="smart_toy"
          title={aiAssignedNotice}
          actions={<Button size="sm" variant="tertiary" onClick={() => setAiAssignedNotice("")} aria-label={tu("close")} icon="close" />}
        >
          {t("ai.assignedBody")}
        </Notice>
      ) : null}

      <div className="grid gap-space-lg lg:grid-cols-[minmax(0,22rem)_minmax(0,1fr)] xl:grid-cols-[minmax(0,26rem)_minmax(0,1fr)] lg:items-start">
        {/* Queue */}
        <section aria-label={t("queue")} className="overflow-hidden rounded-lg border border-rule bg-paper lg:sticky lg:top-20">
          <header className="flex items-center justify-between border-b border-rule px-space-base py-space-md">
            <div>
              <h2 className="text-base font-semibold text-text">{t("queue")}</h2>
              <p className="text-[0.75rem] text-text-faint">{t("order")}</p>
            </div>
            {!loading && !error ? (
              <span className="text-[0.8125rem] text-text-faint">{t("waiting", { count: queue.length })}</span>
            ) : null}
          </header>
          {error ? (
            <ErrorState title={error} action={<Button size="sm" variant="secondary" onClick={() => void loadQueue()}>{tu("retry")}</Button>} />
          ) : loading ? (
            <SkeletonRows rows={5} columns={2} label={tw("loading")} />
          ) : queue.length === 0 ? (
            <EmptyState icon="done_all" title={t("emptyTitle")}>
              {t("emptyBody")}
            </EmptyState>
          ) : (
            <>
            <ul className="divide-y divide-rule lg:max-h-[calc(100dvh-16rem)] lg:overflow-y-auto" onKeyDown={moveRowFocus}>
              {pagedQueue.items.map((item) => {
                const isSelected = item.caseId === selectedId;
                const waited = daysSince(item.openedAt) ?? 0;
                return (
                  <li key={item.caseId}>
                    <button
                      type="button"
                      data-row-open
                      aria-current={isSelected ? "true" : undefined}
                      onClick={() => selectRequest(item.caseId)}
                      className={cn(
                        "flex w-full flex-col gap-1 px-space-base py-space-md text-left transition-colors",
                        isSelected ? "bg-ink-wash" : "hover:bg-paper-tint",
                      )}
                    >
                      <span className="flex items-center justify-between gap-space-sm">
                        <span className="flex min-w-0 items-center gap-1.5">
                          <span className="truncate font-semibold text-text">{item.studentName}</span>
                          {item.pendingTakeOnRequestCount ? (
                            <span
                              className="size-2 shrink-0 rounded-full bg-red-ink"
                              title={t("pendingRequests", { count: item.pendingTakeOnRequestCount })}
                              aria-label={t("pendingRequests", { count: item.pendingTakeOnRequestCount })}
                            />
                          ) : null}
                        </span>
                        {/* Two bare words side by side read as one; a dot keeps severity and priority apart */}
                        <span className="flex shrink-0 items-center gap-1.5">
                          <span title={t("severity")}>
                            <StatusValue field="severity" value={item.severity || "notRated"} size="sm" emphasize />
                          </span>
                          <span aria-hidden className="text-rule-strong">·</span>
                          <span title={t("priority")}>
                            <StatusValue field="priority" value={item.priority} size="sm" />
                          </span>
                        </span>
                      </span>
                      <span className="truncate text-sm text-text-muted">
                        {item.categoryName}
                        {item.subjectCode ? ` · ${item.subjectCode}` : ""}
                      </span>
                      {item.studentEmail ? (
                        <span className="truncate text-[0.8125rem] text-text-muted">{item.studentEmail}</span>
                      ) : null}
                      <span className="flex items-center justify-between text-[0.8125rem] text-text-faint">
                        <span className="font-mono">{item.studentCode}</span>
                        {waited >= OVERDUE_DAYS ? (
                          <span className="inline-flex items-center gap-1 font-semibold text-red-ink">
                            <Icon name="schedule" className="text-[15px]" />
                            {t("overdue", { count: waited })}
                          </span>
                        ) : (
                          <span>{waited === 0 ? t("today") : t("waitedDays", { count: waited })}</span>
                        )}
                      </span>
                    </button>
                  </li>
                );
              })}
            </ul>
            <Pager {...pagedQueue} className="border-t border-rule px-space-base py-space-sm" />
            </>
          )}
        </section>

        {/* Selected request */}
        {selected ? (
          <div className="flex min-w-0 flex-col gap-space-lg">
            <section className="rounded-lg border border-rule bg-paper p-space-lg">
              <div className="flex flex-wrap items-start justify-between gap-space-md">
                <div className="min-w-0">
                  <h2 id="request-heading" tabIndex={-1} className="scroll-mt-20 text-xl font-semibold text-text outline-none">
                    {selected.studentName}
                  </h2>
                  <p className="mt-0.5 text-sm text-text-muted">
                    <span className="font-mono">{selected.studentCode}</span>
                    {selected.studentEmail ? ` · ${selected.studentEmail}` : ""}
                  </p>
                </div>
                <RequestsButton
                  count={selected.pendingTakeOnRequestCount}
                  label={t("requests")}
                  onClick={() =>
                    setRequestsTarget({
                      kind: "case",
                      id: selected.caseId,
                      studentName: selected.studentName,
                      title: selected.categoryName,
                    })
                  }
                />
              </div>
              {/* Severity (Programme Head only) and priority, set straight from the queue */}
              <div className="mt-space-base grid gap-space-md border-t border-rule pt-space-base sm:grid-cols-2">
                <RatingSelect
                  id="case-severity"
                  label={t("severity")}
                  value={selected.severity}
                  options={SEVERITIES}
                  placeholder={tu("status.notrated")}
                  saving={savingRating === "severity"}
                  onChange={(value) => void saveRating("severity", value)}
                />
                <RatingSelect
                  id="case-priority"
                  label={t("priority")}
                  value={selected.priority}
                  options={PRIORITIES}
                  saving={savingRating === "priority"}
                  onChange={(value) => void saveRating("priority", value)}
                />
                {ratingError ? <Notice className="sm:col-span-2" tone="urgent" icon="error" title={ratingError} /> : null}
              </div>
              <dl className="mt-space-base grid gap-space-md border-t border-rule pt-space-base sm:grid-cols-3">
                <div>
                  <dt className="text-[0.8125rem] text-text-faint">{t("type")}</dt>
                  <dd className="mt-0.5 text-sm font-semibold text-text">
                    {tu(`status.${selected.supportType.toLowerCase()}`)}
                  </dd>
                </div>
                <div>
                  <dt className="text-[0.8125rem] text-text-faint">{t("category")}</dt>
                  <dd className="mt-0.5 text-sm font-semibold text-text">
                    {selected.categoryName}
                    {selected.subjectName ? (
                      <span className="block font-normal text-text-muted">
                        {selected.subjectCode} — {selected.subjectName}
                      </span>
                    ) : null}
                  </dd>
                </div>
                <div>
                  <dt className="text-[0.8125rem] text-text-faint">{t("sent")}</dt>
                  <dd className="mt-0.5 font-mono text-[0.8125rem] text-text">{formatDateTime(selected.openedAt)}</dd>
                </div>
              </dl>
              <div className="mt-space-base border-t border-rule pt-space-base">
                <p className="text-[0.8125rem] text-text-faint">{t("reason")}</p>
                <p className="mt-1 whitespace-pre-line text-[0.9375rem] leading-7 text-text">{selected.requestReason}</p>
              </div>
              <div className="mt-space-base border-t border-rule pt-space-base">
                <h3 className="text-sm font-semibold text-text">{t("ai.suitabilityTitle")}</h3>
                <p className="mt-1 text-[0.8125rem] text-text-muted">{t("ai.suitabilityHint")}</p>
                {aiSuitabilityError ? (
                  <p role="alert" className="mt-space-sm text-sm text-red-ink">{aiSuitabilityError}</p>
                ) : aiSuitabilityLoading ? (
                  <p className="mt-space-sm text-sm text-text-muted">{tw("loading")}</p>
                ) : aiSuitability ? (
                  <>
                    {/* The checks that block the hand-over come first, each with its reason;
                        the ones that passed fold away under a count. */}
                    {aiSuitability.rules.some((rule) => !rule.passed) ? (
                      <ul className="mt-space-sm grid gap-1.5">
                        {aiSuitability.rules
                          .filter((rule) => !rule.passed)
                          .map((rule) => (
                            <li key={rule.name} className="flex items-start gap-2 text-sm text-text-muted">
                              <Icon name="cancel" className="mt-0.5 text-[16px] text-red-ink" />
                              <span>
                                <span className="font-medium text-text">{t(`ai.ruleNames.${rule.name}`)}</span>
                                <span className="block text-[0.8125rem]">{t(`ai.ruleReasons.${rule.name}`)}</span>
                              </span>
                            </li>
                          ))}
                      </ul>
                    ) : null}
                    {aiSuitability.rules.some((rule) => rule.passed) ? (
                      <details className="group mt-space-sm">
                        <summary className="inline-flex cursor-pointer list-none items-center gap-1 rounded text-[0.8125rem] font-semibold text-ink hover:text-ink-hover [&::-webkit-details-marker]:hidden">
                          <Icon name="expand_more" className="text-[18px] transition-transform group-open:rotate-180" />
                          {t("ai.passedCount", { count: aiSuitability.rules.filter((rule) => rule.passed).length })}
                        </summary>
                        <ul className="mt-space-xs grid gap-1 pl-space-xs">
                          {aiSuitability.rules
                            .filter((rule) => rule.passed)
                            .map((rule) => (
                              <li key={rule.name} className="flex items-start gap-2 text-sm text-text-muted">
                                <Icon name="check_circle" className="mt-0.5 text-[16px] text-ink" />
                                <span>{t(`ai.ruleNames.${rule.name}`)}</span>
                              </li>
                            ))}
                        </ul>
                      </details>
                    ) : null}
                    <Button
                      className="mt-space-md"
                      icon="smart_toy"
                      loading={aiAssigning}
                      disabled={!aiSuitability.isSuitable || aiAssigning}
                      onClick={() => void assignToAi()}
                    >
                      {t("ai.send")}
                    </Button>
                  </>
                ) : null}
                {aiAssignError ? <p role="alert" className="mt-space-sm text-sm text-red-ink">{aiAssignError}</p> : null}
              </div>
            </section>

            <section className="rounded-lg border border-rule bg-paper">
              <header className="flex flex-wrap items-end justify-between gap-space-md border-b border-rule px-space-lg py-space-md">
                <div>
                  <h2 className="text-base font-semibold text-text">{t("suggestions")}</h2>
                  <p className="text-[0.8125rem] text-text-faint">{t("suggestionsHint")}</p>
                </div>
              </header>
              {suggestionsError ? (
                <ErrorState title={suggestionsError} />
              ) : suggestionsLoading ? (
                <SkeletonRows rows={3} columns={4} label={tw("loading")} />
              ) : suggestions.length === 0 ? (
                <EmptyState icon="person_search" title={t("noSuggestionsTitle")}>
                  {t("noSuggestionsBody")}
                </EmptyState>
              ) : (
                <ul className="divide-y divide-rule">
                  {suggestions.map((suggestion, index) => (
                    <li key={suggestion.advisorId} className="flex flex-wrap items-center gap-x-space-lg gap-y-space-md px-space-lg py-space-base">
                      <div className="flex min-w-0 flex-1 basis-72 items-start gap-space-md">
                        <Avatar initials={getInitials(suggestion.fullName)} />
                        <div className="min-w-0">
                          <p className="flex flex-wrap items-center gap-2 font-semibold text-text">
                            {suggestion.fullName}
                            {index === 0 ? (
                              <span className="rounded-full bg-ink px-2 text-[0.75rem] font-semibold leading-5 text-white">
                                {t("bestFit")}
                              </span>
                            ) : null}
                          </p>
                          <p className="truncate text-[0.8125rem] text-text-faint">
                            {suggestion.facultyName}
                            {suggestion.specialisedSubjectCodes.length
                              ? ` · ${suggestion.specialisedSubjectCodes.join(", ")}`
                              : ""}
                          </p>
                          <ul className="mt-1.5 flex flex-wrap gap-1.5">
                            {reasonTags(suggestion, t).map((reason) => (
                              <li
                                key={reason}
                                className="rounded-md border border-rule bg-paper-tint px-1.5 py-0.5 text-[0.75rem] text-text-muted"
                              >
                                {reason}
                              </li>
                            ))}
                          </ul>
                        </div>
                      </div>
                      <div className="w-32 shrink-0" aria-label={t("openCases", { count: suggestion.openCaseCount })}>
                        <p className="text-[0.8125rem] text-text-muted">
                          <span className="font-mono font-medium text-text">{suggestion.openCaseCount}</span>{" "}
                          {t("openCasesLabel")}
                        </p>
                        <span aria-hidden className="mt-1 block h-1 rounded-full bg-rule">
                          <span
                            className="block h-1 rounded-full bg-text-faint"
                            style={{ width: `${Math.round((suggestion.openCaseCount / maxLoad) * 100)}%` }}
                          />
                        </span>
                      </div>
                      <Button
                        className="max-sm:w-full"
                        variant={index === 0 ? "primary" : "secondary"}
                        loading={assigning === suggestion.advisorId}
                        disabled={assigning !== null}
                        onClick={() => void assign(suggestion)}
                      >
                        {t("assign")}
                      </Button>
                    </li>
                  ))}
                </ul>
              )}
              {assignError ? (
                <div className="border-t border-rule px-space-lg py-space-md">
                  <Notice tone="urgent" icon="error" title={assignError} />
                </div>
              ) : null}
            </section>
          </div>
        ) : !loading && queue.length === 0 ? null : (
          <div className="hidden rounded-lg border border-dashed border-rule-strong p-space-xl text-center text-sm text-text-faint lg:block">
            <Icon name="arrow_back" className="mr-1 align-middle text-[18px]" />
            {t("pick")}
          </div>
        )}
      </div>
      <section className="overflow-hidden rounded-lg border border-rule bg-paper">
        <header className="flex items-center justify-between border-b border-rule px-space-lg py-space-md">
          <div>
            <h2 className="text-base font-semibold text-text">{t("ai.handledTitle")}</h2>
            <p className="text-[0.8125rem] text-text-faint">{t("ai.handledHint")}</p>
          </div>
          <Button icon="refresh" variant="secondary" onClick={() => void loadAiCases()} disabled={aiCasesLoading}>
            {tw("refresh")}
          </Button>
        </header>
        {aiCasesError ? (
          <ErrorState title={aiCasesError} action={<Button size="sm" variant="secondary" onClick={() => void loadAiCases()}>{tu("retry")}</Button>} />
        ) : aiCasesLoading ? (
          <SkeletonRows rows={2} columns={3} label={tw("loading")} />
        ) : aiCases.length === 0 ? (
          <EmptyState icon="smart_toy" title={t("ai.emptyTitle")}>{t("ai.emptyBody")}</EmptyState>
        ) : (
          <ul className="divide-y divide-rule">
            {aiCases.map((item) => (
              <li key={item.caseId} className="flex flex-wrap items-start justify-between gap-space-md px-space-lg py-space-base">
                <div className="min-w-0 flex-1">
                  <p className="font-semibold text-text">{item.studentName}</p>
                  <p className="text-sm text-text-muted">{item.categoryName} · {formatDateTime(item.openedAt)}</p>
                  <p className="mt-1 line-clamp-2 text-sm text-text-faint">{item.requestReason}</p>
                </div>
                <div className="flex flex-wrap gap-space-sm">
                  <Button
                    variant="secondary"
                    icon="forum"
                    onClick={() => {
                      setCloseAiError("");
                      setReviewingAiCase(item);
                    }}
                  >
                    {t("ai.review")}
                  </Button>
                  <Button
                    variant="secondary"
                    icon="person"
                    loading={returningAiCase === item.caseId}
                    disabled={returningAiCase !== null || closingAiCase !== null}
                    onClick={() => void returnAiCase(item)}
                  >
                    {t("ai.return")}
                  </Button>
                </div>
              </li>
            ))}
          </ul>
        )}
        {returnAiError ? <div className="border-t border-rule px-space-lg py-space-md"><Notice tone="urgent" icon="error" title={returnAiError} /></div> : null}
      </section>
      <TakeOnRequestsDrawer
        target={requestsTarget}
        onClose={() => setRequestsTarget(null)}
        onChanged={() => void Promise.all([loadQueue(), loadAiCases()])}
      />
      <Drawer
        open={reviewingAiCase !== null}
        onClose={() => {
          if (closingAiCase === null) setReviewingAiCase(null);
        }}
        title={reviewingAiCase ? t("ai.reviewTitle", { student: reviewingAiCase.studentName }) : t("ai.review")}
        description={reviewingAiCase?.categoryName}
        closeLabel={tu("close")}
        width="lg"
        footer={
          reviewingAiCase ? (
            <>
              <Button
                variant="secondary"
                icon="person"
                disabled={closingAiCase !== null || returningAiCase !== null}
                loading={returningAiCase === reviewingAiCase.caseId}
                onClick={() => void returnAiCase(reviewingAiCase)}
              >
                {t("ai.return")}
              </Button>
              <Button
                variant="destructive"
                icon="lock"
                loading={closingAiCase === reviewingAiCase.caseId}
                disabled={closingAiCase !== null || returningAiCase !== null}
                onClick={() => void closeAiCase(reviewingAiCase)}
              >
                {t("ai.close")}
              </Button>
            </>
          ) : null
        }
      >
        {reviewingAiCase ? (
          <div className="flex flex-col gap-space-lg">
            <section className="rounded-md border border-rule bg-paper-tint p-space-base">
              <h3 className="text-sm font-semibold text-text">{t("ai.originalRequest")}</h3>
              <p className="mt-space-sm whitespace-pre-wrap text-sm leading-6 text-text">{reviewingAiCase.requestReason}</p>
            </section>
            <CaseMessages
              caseId={reviewingAiCase.caseId}
              viewerId=""
              audience="staff"
              canWrite={false}
              readOnlyMessage={t("ai.reviewReadOnly")}
            />
            {closeAiError ? <Notice tone="urgent" icon="error" title={closeAiError} /> : null}
          </div>
        ) : null}
      </Drawer>
      {confirmDialog}
    </div>
  );
}

/** A severity or priority picker that saves as soon as another value is chosen. */
function RatingSelect({
  id,
  label,
  value,
  options,
  placeholder,
  saving,
  onChange,
}: {
  id: string;
  label: string;
  value: string;
  options: string[];
  placeholder?: string;
  saving: boolean;
  onChange: (value: string) => void;
}) {
  const tu = useTranslations("ui");
  return (
    <div>
      <label htmlFor={id} className="mb-1 block text-[0.8125rem] text-text-faint">
        {label}
      </label>
      <select
        id={id}
        className={cn(controlClass, "h-9 w-full")}
        value={value}
        disabled={saving}
        onChange={(event) => onChange(event.target.value)}
      >
        {!value && placeholder ? <option value="">{placeholder}</option> : null}
        {options.map((option) => (
          <option key={option} value={option}>
            {tu(`status.${option}`)}
          </option>
        ))}
      </select>
    </div>
  );
}

function reasonTags(
  suggestion: Suggestion,
  t: ReturnType<typeof useTranslations<"ui.matching">>,
): string[] {
  if (suggestion.matchReasons.length) return suggestion.matchReasons;
  const tags: string[] = [];
  if (suggestion.isFamiliarAdvisor) tags.push(t("reasonFamiliar"));
  if (suggestion.isSubjectSpecialist) tags.push(t("reasonSpecialist"));
  if (suggestion.isGeneralAdvisor) tags.push(t("reasonGeneral"));
  if (suggestion.isSameFaculty) tags.push(t("reasonFaculty"));
  return tags;
}

/** Optional reason for the match, written where the decision is confirmed. */
function AssignNote({
  label,
  placeholder,
  hint,
  maxLength = 2000,
  onChange,
}: {
  label: string;
  placeholder: string;
  hint: string;
  maxLength?: number;
  onChange: (value: string) => void;
}) {
  const [value, setValue] = useState("");
  return (
    <div className="mt-space-md">
      <label htmlFor="assign-note" className="mb-1 block text-[0.8125rem] font-semibold text-text">
        {label}
      </label>
      <textarea
        id="assign-note"
        className={cn(controlClass, "min-h-16 w-full py-2 text-sm text-text")}
        maxLength={maxLength}
        placeholder={placeholder}
        value={value}
        onChange={(event) => {
          setValue(event.target.value);
          onChange(event.target.value);
        }}
      />
      <p className="mt-1 text-[0.75rem] text-text-faint">{hint}</p>
    </div>
  );
}
