"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useTranslations } from "next-intl";
import { ApiError } from "@/lib/api-contract";
import { clientApiGet, clientApiPut } from "@/lib/client-api";
import { cn } from "@/lib/cn";
import { formatDateTime } from "@/lib/format";
import { listOf, str, unwrap } from "@/components/case/case-api";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { Notice } from "@/components/ui/notice";
import { PageHeader } from "@/components/ui/page-header";
import { EmptyState, ErrorState, SkeletonRows } from "@/components/ui/states";
import { StatusValue } from "@/components/ui/status-value";

interface ReceivedRequest {
  consentRequestId: string;
  advisorId: string;
  consentPurposeId: string;
  dataAttributeId: string;
  advisorFullName: string;
  attributeName: string;
  purposeName: string;
  purposeStated: string;
  requestedAt: string;
  respondedAt: string;
  status: string;
}

/** Requests sent together (same advisor, purpose, reason and time) are shown as one request with several items. */
interface RequestGroup {
  key: string;
  advisorFullName: string;
  purposeName: string;
  purposeStated: string;
  requestedAt: string;
  items: ReceivedRequest[];
}

type Answer = "grant" | "deny";

function toRequest(record: Record<string, unknown>): ReceivedRequest {
  return {
    consentRequestId: str(record.consentRequestId),
    advisorId: str(record.advisorId),
    consentPurposeId: str(record.consentPurposeId),
    dataAttributeId: str(record.dataAttributeId),
    advisorFullName: str(record.advisorFullName),
    attributeName: str(record.attributeName),
    purposeName: str(record.purposeName),
    purposeStated: str(record.purposeStated),
    requestedAt: str(record.requestedAt),
    respondedAt: str(record.respondedAt),
    status: str(record.status) || "pending",
  };
}

function toGroups(requests: ReceivedRequest[]): RequestGroup[] {
  const map = new Map<string, RequestGroup>();
  for (const item of requests) {
    // Same second: the rows of one batch share one time
    const key = [item.advisorId, item.consentPurposeId, item.purposeStated, item.requestedAt.slice(0, 19)].join("|");
    const group = map.get(key);
    if (group) group.items.push(item);
    else
      map.set(key, {
        key,
        advisorFullName: item.advisorFullName,
        purposeName: item.purposeName,
        purposeStated: item.purposeStated,
        requestedAt: item.requestedAt,
        items: [item],
      });
  }
  return [...map.values()]
    .map((group) => ({ ...group, items: group.items.sort((a, b) => a.attributeName.localeCompare(b.attributeName)) }))
    .sort((a, b) => b.requestedAt.localeCompare(a.requestedAt));
}

const errorText = (cause: unknown, fallback: string) =>
  cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : fallback;

/**
 * The student's data requests from advisors. Each request lists every data
 * attribute the advisor asked for, with the advisor's reason; the student
 * chooses Share or Don't share for each item and sends one answer. Answered
 * requests stay below as history.
 */
export function StudentConsentRequests() {
  const t = useTranslations("ui.studentConsentRequests");
  const [requests, setRequests] = useState<ReceivedRequest[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [answers, setAnswers] = useState<Record<string, Answer>>({});
  const [sendingKey, setSendingKey] = useState("");
  const [flash, setFlash] = useState<{ ok: boolean; message: string } | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const payload = await clientApiGet<unknown>("ConsentRequests/me/received");
      setRequests(listOf(payload).map(toRequest));
    } catch (cause) {
      setRequests([]);
      setError(errorText(cause, t("loadError")));
    } finally {
      setLoading(false);
    }
  }, [t]);

  useEffect(() => {
    const timer = window.setTimeout(() => void load(), 0);
    return () => window.clearTimeout(timer);
  }, [load]);

  const pendingGroups = useMemo(() => toGroups(requests.filter((item) => item.status === "pending")), [requests]);
  const history = useMemo(
    () =>
      requests
        .filter((item) => item.status !== "pending")
        .sort((a, b) => (b.respondedAt || b.requestedAt).localeCompare(a.respondedAt || a.requestedAt)),
    [requests],
  );

  function answer(id: string, value: Answer) {
    setFlash(null);
    setAnswers((current) => ({ ...current, [id]: value }));
  }

  function answerAll(group: RequestGroup, value: Answer) {
    setFlash(null);
    setAnswers((current) => ({
      ...current,
      ...Object.fromEntries(group.items.map((item) => [item.consentRequestId, value])),
    }));
  }

  async function send(group: RequestGroup) {
    const decisions = group.items
      .filter((item) => answers[item.consentRequestId])
      .map((item) => ({ consentRequestId: item.consentRequestId, grant: answers[item.consentRequestId] === "grant" }));
    if (!decisions.length) return;
    setSendingKey(group.key);
    setFlash(null);
    try {
      const payload = await clientApiPut<unknown>("ConsentRequests/respond", { decisions });
      const record = unwrap(payload) ?? {};
      const granted = typeof record.grantedCount === "number" ? record.grantedCount : decisions.filter((d) => d.grant).length;
      const denied = typeof record.deniedCount === "number" ? record.deniedCount : decisions.length - granted;
      setFlash({ ok: true, message: t("answered", { granted, denied, advisor: group.advisorFullName }) });
      setAnswers((current) => {
        const next = { ...current };
        for (const decision of decisions) delete next[decision.consentRequestId];
        return next;
      });
      await load();
    } catch (cause) {
      setFlash({ ok: false, message: errorText(cause, t("answerError")) });
    } finally {
      setSendingKey("");
    }
  }

  return (
    <div className="flex flex-col gap-space-lg">
      <PageHeader title={t("title")} description={t("description")} />

      {flash ? (
        <Notice tone={flash.ok ? "ontrack" : "urgent"} icon={flash.ok ? "check_circle" : "error"} title={flash.message} />
      ) : null}

      {loading ? (
        <div className="rounded-lg border border-rule bg-paper">
          <SkeletonRows rows={3} columns={3} label={t("loading")} />
        </div>
      ) : error ? (
        <ErrorState
          title={error}
          action={
            <Button size="sm" variant="secondary" onClick={() => void load()}>
              {t("retry")}
            </Button>
          }
        />
      ) : (
        <>
          <section aria-labelledby="pending-requests" className="flex flex-col gap-space-md">
            <h2 id="pending-requests" className="text-base font-semibold text-text">
              {t("pendingTitle", { count: pendingGroups.length })}
            </h2>
            {pendingGroups.length === 0 ? (
              <div className="rounded-lg border border-rule bg-paper">
                <EmptyState icon="mark_email_read" title={t("emptyTitle")}>
                  {t("emptyBody")}
                </EmptyState>
              </div>
            ) : (
              pendingGroups.map((group) => {
                const answeredCount = group.items.filter((item) => answers[item.consentRequestId]).length;
                return (
                  <article key={group.key} className="rounded-lg border border-rule bg-paper">
                    <header className="flex flex-wrap items-start justify-between gap-space-md border-b border-rule px-space-lg py-space-md">
                      <div className="min-w-0">
                        <p className="text-base font-semibold text-text">
                          {t("asks", { advisor: group.advisorFullName, count: group.items.length })}
                        </p>
                        <p className="mt-0.5 text-[0.8125rem] text-text-muted">
                          {group.purposeName} · {formatDateTime(group.requestedAt)}
                        </p>
                      </div>
                      <div className="flex gap-space-sm">
                        <Button size="sm" variant="secondary" icon="done_all" onClick={() => answerAll(group, "grant")}>
                          {t("shareAll")}
                        </Button>
                        <Button size="sm" variant="tertiary" icon="block" onClick={() => answerAll(group, "deny")}>
                          {t("denyAll")}
                        </Button>
                      </div>
                    </header>

                    {group.purposeStated ? (
                      <p className="mx-space-lg mt-space-md whitespace-pre-line rounded-md bg-paper-tint px-space-md py-space-sm text-sm leading-6 text-text">
                        <span className="mr-1 font-semibold">{t("reason")}</span>
                        {group.purposeStated}
                      </p>
                    ) : null}

                    <ul className="divide-y divide-rule px-space-lg py-space-sm">
                      {group.items.map((item) => {
                        const value = answers[item.consentRequestId];
                        return (
                          <li key={item.consentRequestId} className="flex flex-wrap items-center justify-between gap-space-md py-space-sm">
                            <span className="flex items-center gap-space-sm text-sm font-semibold text-text">
                              <Icon name="lab_profile" className="text-[18px] text-text-faint" />
                              {item.attributeName}
                            </span>
                            <span role="radiogroup" aria-label={item.attributeName} className="inline-flex overflow-hidden rounded-md border border-rule-strong">
                              <button
                                type="button"
                                role="radio"
                                aria-checked={value === "grant"}
                                onClick={() => answer(item.consentRequestId, "grant")}
                                className={cn(
                                  "inline-flex h-8 items-center gap-1 px-3 text-[0.8125rem] font-semibold",
                                  value === "grant" ? "bg-status-ontrack-surface text-status-ontrack-text" : "bg-paper text-text-muted hover:bg-paper-tint",
                                )}
                              >
                                <Icon name="check" className="text-[16px]" />
                                {t("share")}
                              </button>
                              <button
                                type="button"
                                role="radio"
                                aria-checked={value === "deny"}
                                onClick={() => answer(item.consentRequestId, "deny")}
                                className={cn(
                                  "inline-flex h-8 items-center gap-1 border-l border-rule-strong px-3 text-[0.8125rem] font-semibold",
                                  value === "deny" ? "bg-status-urgent-surface text-status-urgent-text" : "bg-paper text-text-muted hover:bg-paper-tint",
                                )}
                              >
                                <Icon name="close" className="text-[16px]" />
                                {t("deny")}
                              </button>
                            </span>
                          </li>
                        );
                      })}
                    </ul>

                    <footer className="flex flex-wrap items-center gap-space-sm border-t border-rule px-space-lg py-space-md">
                      <Button
                        icon="send"
                        disabled={answeredCount === 0 || sendingKey !== ""}
                        loading={sendingKey === group.key}
                        onClick={() => void send(group)}
                      >
                        {t("send")}
                      </Button>
                      <span className="text-[0.8125rem] text-text-faint">
                        {t("answeredOf", { answered: answeredCount, count: group.items.length })}
                      </span>
                    </footer>
                  </article>
                );
              })
            )}
          </section>

          {history.length ? (
            <section aria-labelledby="answered-requests" className="rounded-lg border border-rule bg-paper">
              <h2 id="answered-requests" className="border-b border-rule px-space-lg py-space-md text-base font-semibold text-text">
                {t("historyTitle")}
              </h2>
              <div className="overflow-x-auto">
                <table className="w-full min-w-[640px] border-collapse text-left text-sm">
                  <thead className="bg-paper-tint">
                    <tr className="border-b border-rule text-[0.75rem] font-semibold text-text-faint">
                      <th scope="col" className="h-9 px-space-lg">{t("colAttribute")}</th>
                      <th scope="col" className="h-9 px-space-sm">{t("colAdvisor")}</th>
                      <th scope="col" className="h-9 px-space-sm">{t("colPurpose")}</th>
                      <th scope="col" className="h-9 px-space-sm">{t("colStatus")}</th>
                      <th scope="col" className="h-9 px-space-lg">{t("colAnsweredAt")}</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-rule">
                    {history.map((item) => (
                      <tr key={item.consentRequestId}>
                        <td className="px-space-lg py-space-sm font-semibold text-text">{item.attributeName}</td>
                        <td className="px-space-sm py-space-sm text-text">{item.advisorFullName}</td>
                        <td className="px-space-sm py-space-sm text-text-muted">{item.purposeName}</td>
                        <td className="px-space-sm py-space-sm">
                          <StatusValue field="status" value={item.status} size="sm" />
                        </td>
                        <td className="px-space-lg py-space-sm font-mono text-[0.8125rem] text-text-muted">
                          {item.respondedAt ? formatDateTime(item.respondedAt) : "—"}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          ) : null}
        </>
      )}
    </div>
  );
}
