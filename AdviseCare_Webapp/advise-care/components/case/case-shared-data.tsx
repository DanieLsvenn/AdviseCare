"use client";

import { useCallback, useEffect, useState } from "react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { ApiError, isRecord } from "@/lib/api-contract";
import { clientApiGet } from "@/lib/client-api";
import { formatDateTime } from "@/lib/format";
import { listOf, str, unwrap, type CaseRecord } from "@/components/case/case-api";
import { Button } from "@/components/ui/button";
import { Icon } from "@/components/ui/icon";
import { Notice } from "@/components/ui/notice";
import { EmptyState, ErrorState, SkeletonRows } from "@/components/ui/states";
import { cn } from "@/lib/cn";
import { NotSharedValue, RequestConsentButton, type ConsentRequestTarget } from "@/components/advisor/not-shared-request";

interface DataValue {
  dataAttributeId: string;
  attributeName: string;
  termName: string;
  value: string;
  provenanceNote: string;
  validFrom: string;
  isShared: boolean;
  isMissing: boolean;
  isErased: boolean;
}

function toValue(record: Record<string, unknown>): DataValue {
  return {
    dataAttributeId: str(record.dataAttributeId),
    attributeName: str(record.attributeName),
    termName: str(record.termName),
    value: record.value === null || record.value === undefined ? "" : str(record.value),
    provenanceNote: str(record.provenanceNote),
    validFrom: str(record.validFrom),
    isShared: record.isShared === true,
    isMissing: record.isMissing === true,
    isErased: record.isErased === true,
  };
}

/**
 * What the student shared with this request (CASE_ATTRIBUTE) and why.
 * The student sees the attributes and their own notes. The case's advisor
 * also sees the values, read through the access guard with this case's id
 * (so only attributes consented under the case category's purpose show a
 * value, and every value shown is logged).
 */
export function CaseSharedData({
  record,
  audience,
  canReadValues = false,
  className = "",
}: {
  record: CaseRecord;
  audience: "student" | "staff";
  canReadValues?: boolean;
  className?: string;
}) {
  const t = useTranslations("ui.caseShared");
  const [values, setValues] = useState<DataValue[]>([]);
  const [loading, setLoading] = useState(canReadValues);
  const [error, setError] = useState("");
  // "Not shared" items the advisor ticked to ask for in one consent request
  const [ticked, setTicked] = useState<Set<string>>(new Set());

  const load = useCallback(async () => {
    if (!canReadValues) return;
    setLoading(true);
    setError("");
    try {
      const payload = await clientApiGet<unknown>(
        `StudentData/students/${encodeURIComponent(record.studentId)}`,
        { query: { caseId: record.caseId } },
      );
      const data = unwrap(payload);
      const list = isRecord(data) && Array.isArray(data.values) ? listOf(data.values) : listOf(payload);
      setValues(list.map(toValue));
    } catch (cause) {
      setError(cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : t("loadError"));
    } finally {
      setLoading(false);
    }
  }, [canReadValues, record.caseId, record.studentId, t]);

  useEffect(() => {
    const timer = window.setTimeout(() => void load(), 0);
    return () => window.clearTimeout(timer);
  }, [load]);

  // The case's advisor can ask for what is not shared, under the case's purpose
  const requestTarget: ConsentRequestTarget | undefined = canReadValues
    ? { studentId: record.studentId, caseId: record.caseId, purposeId: record.consentPurposeId || undefined }
    : undefined;
  const toggleTick = (id: string) =>
    setTicked((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  const notes = new Map(record.sharedAttributes.map((item) => [item.dataAttributeId, item]));
  const offeredIds = new Set(record.sharedAttributes.map((item) => item.dataAttributeId));

  // The advisor sees every value of the purpose, the attributes offered with this request first
  const rows = canReadValues
    ? [...values].sort(
        (a, b) =>
          Number(offeredIds.has(b.dataAttributeId)) - Number(offeredIds.has(a.dataAttributeId)) ||
          a.attributeName.localeCompare(b.attributeName),
      )
    : [];

  return (
    <section className={cn("rounded-lg border border-rule bg-paper p-space-lg", className)}>
      <div className="mb-space-md flex flex-wrap items-start justify-between gap-space-sm">
        <div className="flex items-start gap-space-sm">
          <Icon name="lab_profile" className="mt-0.5 text-[20px] text-ink" />
          <div>
            <h2 className="text-base font-semibold text-text">
              {audience === "student" ? t("titleStudent") : t("titleStaff")}
            </h2>
            <p className="mt-1 text-[0.8125rem] leading-5 text-text-muted">
              {audience === "student" ? t("introStudent") : canReadValues ? t("introAdvisor") : t("introStaff")}
            </p>
          </div>
        </div>
        {canReadValues ? (
          <Link
            href={`/advisor/students/${encodeURIComponent(record.studentId)}?caseId=${encodeURIComponent(record.caseId)}`}
            className="inline-flex items-center gap-1 text-sm font-semibold text-ink hover:underline"
          >
            {t("openFull")}
            <Icon name="chevron_right" className="text-[18px]" />
          </Link>
        ) : null}
      </div>

      {canReadValues ? (
        loading ? (
          <div className="rounded-md border border-rule">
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
        ) : rows.length ? (
          <>
          {requestTarget && rows.every((row) => !row.isShared) ? (
            <Notice
              tone="attention"
              icon="lock"
              title={t("nothingSharedTitle")}
              actions={<RequestConsentButton target={requestTarget} />}
              className="mb-space-md"
            >
              {t("nothingSharedBody")}
            </Notice>
          ) : null}
          {requestTarget && ticked.size ? (
            <div className="sticky top-16 z-20 mb-space-sm flex flex-wrap items-center justify-between gap-space-sm rounded-md border border-ink/30 bg-ink-wash px-space-md py-space-sm">
              <span className="text-sm font-semibold text-ink">{t("tickedCount", { count: ticked.size })}</span>
              <span className="flex items-center gap-space-sm">
                <Button size="sm" variant="tertiary" onClick={() => setTicked(new Set())}>
                  {t("clearTicks")}
                </Button>
                <RequestConsentButton
                  target={{ ...requestTarget, dataAttributeIds: [...ticked] }}
                  label={t("requestTicked", { count: ticked.size })}
                />
              </span>
            </div>
          ) : null}
          <ul className="divide-y divide-rule rounded-md border border-rule">
            {rows.map((row) => {
              const note = notes.get(row.dataAttributeId);
              // Only a value that exists but is not shared can be asked for
              const askable = Boolean(requestTarget) && !row.isShared && !row.isErased && Boolean(row.dataAttributeId);
              const isTicked = askable && ticked.has(row.dataAttributeId);
              return (
                <li
                  key={`${row.dataAttributeId}-${row.termName}`}
                  className={cn("group px-space-base py-space-sm", isTicked && "bg-ink-wash/60")}
                >
                  <div className="flex flex-wrap items-baseline justify-between gap-x-space-md gap-y-1">
                    <p className="flex items-baseline text-sm font-semibold text-text">
                      {askable ? (
                        <input
                          type="checkbox"
                          checked={isTicked}
                          onChange={() => toggleTick(row.dataAttributeId)}
                          aria-label={t("tickLabel", { name: row.attributeName })}
                          className={cn(
                            "mr-space-sm size-4 shrink-0 self-center accent-[#2142b8] transition-opacity focus-visible:opacity-100 group-hover:opacity-100",
                            isTicked ? "opacity-100" : "opacity-0",
                          )}
                        />
                      ) : null}
                      <span>
                      {row.attributeName}
                      {row.termName ? (
                        <span className="ml-space-sm text-[0.75rem] font-normal text-text-faint">{row.termName}</span>
                      ) : null}
                      {offeredIds.has(row.dataAttributeId) ? (
                        <span className="ml-space-sm text-[0.75rem] font-normal text-ink">{t("offered")}</span>
                      ) : null}
                      </span>
                    </p>
                    <p className="font-mono text-sm text-text">
                      {row.isErased ? (
                        t("erased")
                      ) : !row.isShared ? (
                        requestTarget ? (
                          <NotSharedValue
                            label={t("notShared")}
                            target={{ ...requestTarget, dataAttributeId: row.dataAttributeId || undefined }}
                          />
                        ) : (
                          t("notShared")
                        )
                      ) : row.isMissing || !row.value ? (
                        t("missing")
                      ) : (
                        row.value
                      )}
                    </p>
                  </div>
                  {row.isShared && row.provenanceNote ? (
                    <p className="mt-0.5 text-[0.75rem] text-text-faint">
                      {row.provenanceNote}
                      {row.validFrom ? ` · ${formatDateTime(row.validFrom)}` : ""}
                    </p>
                  ) : null}
                  {note?.shareReason ? (
                    <p className="mt-space-sm whitespace-pre-line rounded-md bg-paper-tint px-space-md py-space-sm text-sm leading-6 text-text">
                      <span className="mr-1 font-semibold">{t("studentNote")}</span>
                      {note.shareReason}
                    </p>
                  ) : null}
                </li>
              );
            })}
          </ul>
          </>
        ) : (
          <EmptyState
            icon="lab_profile"
            title={t("noValues")}
            action={requestTarget ? <RequestConsentButton target={requestTarget} size="md" /> : undefined}
          >
            {t("noValuesHint")}
          </EmptyState>
        )
      ) : record.sharedAttributes.length ? (
        <ul className="divide-y divide-rule rounded-md border border-rule">
          {record.sharedAttributes.map((item) => (
            <li key={item.dataAttributeId} className="px-space-base py-space-sm">
              <p className="text-sm font-semibold text-text">{item.attributeName}</p>
              <p className="mt-0.5 whitespace-pre-line text-sm leading-6 text-text-muted">
                {item.shareReason || t("noNote")}
              </p>
            </li>
          ))}
        </ul>
      ) : (
        <p className="text-sm text-text-muted">{audience === "student" ? t("noneStudent") : t("noneStaff")}</p>
      )}
    </section>
  );
}
