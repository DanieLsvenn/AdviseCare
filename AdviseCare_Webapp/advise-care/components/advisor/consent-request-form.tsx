"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { useSearchParams, type ReadonlyURLSearchParams } from "next/navigation";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { ApiError, isRecord } from "@/lib/api-contract";
import { clientApiGet, clientApiPost } from "@/lib/client-api";
import { cn } from "@/lib/cn";
import { announceRecordsChanged } from "@/lib/records-changed";
import { listOf, str, unwrap } from "@/components/case/case-api";
import { SearchPicker } from "@/components/workspace/search-picker";
import { Button } from "@/components/ui/button";
import { Field, Select, TextArea } from "@/components/ui/field";
import { Icon } from "@/components/ui/icon";
import { Notice } from "@/components/ui/notice";

interface Purpose {
  id: string;
  name: string;
}

interface Attribute {
  id: string;
  name: string;
  description: string;
}

interface Outcome {
  ok: boolean;
  message: string;
  detail?: string;
}

// The same student search as everywhere else, by name, student code or (pasted) email
const studentSource = {
  path: "StudentProfiles/search",
  valueKey: "studentId",
  labelKeys: ["fullName"],
  detailKeys: ["studentCode", "email"],
  searchKeys: ["fullName", "studentCode", "email"],
};

/** The attribute ids passed in the link: ?attributeId= (one) and/or ?attributeIds=a,b (several). */
function prefilledAttributeIds(params: URLSearchParams | ReadonlyURLSearchParams): string[] {
  const many = (params.get("attributeIds") ?? "").split(",").map((id) => id.trim()).filter(Boolean);
  const one = params.get("attributeId");
  return [...new Set([...(one ? [one] : []), ...many])];
}

const errorText = (cause: unknown, fallback: string) =>
  cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : fallback;

/**
 * The advisor asks a student for consent: find the student (type, or paste an
 * email or full name), choose the purpose, tick every data attribute needed
 * and give one reason. One request goes out per attribute, all at once, and
 * the student grants or denies each.
 *
 * Opened from a "Not shared" value (?studentId=&attributeId=&purposeId=&caseId=)
 * the student, the purpose and that attribute are filled in.
 */
export function ConsentRequestForm() {
  const t = useTranslations("ui.consentRequestForm");
  const params = useSearchParams();
  const fromCaseId = params.get("caseId") ?? "";
  const [studentId, setStudentId] = useState(params.get("studentId") ?? "");
  const [studentLabel, setStudentLabel] = useState("");
  const [purposes, setPurposes] = useState<Purpose[]>([]);
  const [purposeId, setPurposeId] = useState(params.get("purposeId") ?? "");
  const [attributes, setAttributes] = useState<Attribute[]>([]);
  const [attributesLoading, setAttributesLoading] = useState(false);
  const [pendingIds, setPendingIds] = useState<Set<string>>(new Set());
  // Opened from the case page: one attribute (?attributeId=) or several ticked ones (?attributeIds=a,b)
  const [selected, setSelected] = useState<Set<string>>(() => new Set(prefilledAttributeIds(params)));
  const [purposeStated, setPurposeStated] = useState("");
  const [sending, setSending] = useState(false);
  const [outcome, setOutcome] = useState<Outcome | null>(null);
  const [open, setOpen] = useState(Boolean(params.get("studentId")));

  // Purposes an advisor may ask under: active, not the statistics one
  useEffect(() => {
    let active = true;
    void clientApiGet<unknown>("ConsentPurposes")
      .then(async (payload) => {
        const list = listOf(payload)
          .filter((item) => str(item.status) === "active" && item.isForStatistics !== true)
          .map((item) => ({ id: str(item.consentPurposeId), name: str(item.purposeName) }))
          .sort((a, b) => a.name.localeCompare(b.name));
        if (!active) return;
        setPurposes(list);
        // Opened for an attribute but no purpose: take the first purpose that covers it
        const attributeId = prefilledAttributeIds(params)[0];
        if (!params.get("purposeId") && attributeId) {
          const links = listOf(
            await clientApiGet<unknown>("ConsentPurposes/purpose-attributes/search", {
              query: { dataAttributeId: attributeId },
            }).catch(() => []),
          );
          const match = list.find((purpose) => links.some((link) => str(link.consentPurposeId) === purpose.id));
          if (active && match) setPurposeId(match.id);
        }
      })
      .catch(() => {
        if (active) setPurposes([]);
      });
    return () => {
      active = false;
    };
  }, [params]);

  // The student filled in from a link: show who it is, as the search would
  useEffect(() => {
    const prefilled = params.get("studentId");
    if (!prefilled) return;
    let active = true;
    void clientApiGet<unknown>(`StudentProfiles/${encodeURIComponent(prefilled)}`)
      .then((payload) => {
        const record = unwrap(payload);
        if (!active || !record) return;
        setStudentLabel(
          [str(record.fullName), str(record.studentCode), str(record.email)].filter(Boolean).join(" · "),
        );
      })
      .catch(() => undefined);
    return () => {
      active = false;
    };
  }, [params]);

  // The attributes the chosen purpose covers (active only)
  useEffect(() => {
    if (!purposeId) return;
    let active = true;
    const timer = window.setTimeout(() => {
      setAttributesLoading(true);
      void clientApiGet<unknown>(`ConsentPurposes/${encodeURIComponent(purposeId)}`)
        .then((payload) => {
          const record = unwrap(payload);
          const list = record && Array.isArray(record.dataAttributes) ? listOf(record.dataAttributes) : [];
          if (!active) return;
          const next = list
            .filter((item) => str(item.status) === "active")
            .map((item) => ({
              id: str(item.dataAttributeId),
              name: str(item.attributeName),
              description: str(item.attributeDescription),
            }))
            .sort((a, b) => a.name.localeCompare(b.name));
          setAttributes(next);
          // Keep only ticks that this purpose covers
          setSelected((current) => new Set([...current].filter((id) => next.some((item) => item.id === id))));
        })
        .catch(() => {
          if (active) setAttributes([]);
        })
        .finally(() => {
          if (active) setAttributesLoading(false);
        });
    }, 0);
    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [purposeId]);

  // What this advisor already asked this student for and is still waiting on
  const loadPending = useCallback(async () => {
    if (!studentId || !purposeId) {
      setPendingIds(new Set());
      return;
    }
    const payload = await clientApiGet<unknown>("ConsentRequests/me/sent").catch(() => []);
    setPendingIds(
      new Set(
        listOf(payload)
          .filter(
            (item) =>
              str(item.studentId) === studentId &&
              str(item.consentPurposeId) === purposeId &&
              str(item.status) === "pending",
          )
          .map((item) => str(item.dataAttributeId)),
      ),
    );
  }, [purposeId, studentId]);

  useEffect(() => {
    const timer = window.setTimeout(() => void loadPending(), 0);
    return () => window.clearTimeout(timer);
  }, [loadPending]);

  const askable = useMemo(() => attributes.filter((item) => !pendingIds.has(item.id)), [attributes, pendingIds]);
  const chosen = askable.filter((item) => selected.has(item.id));
  const canSend = Boolean(studentId && purposeId && chosen.length && purposeStated.trim()) && !sending;

  function toggle(id: string) {
    setOutcome(null);
    setSelected((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  function toggleAll() {
    setOutcome(null);
    setSelected(chosen.length === askable.length ? new Set() : new Set(askable.map((item) => item.id)));
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!canSend) return;
    setSending(true);
    setOutcome(null);
    try {
      const payload = await clientApiPost<unknown>("ConsentRequests/batch", {
        studentId,
        consentPurposeId: purposeId,
        dataAttributeIds: chosen.map((item) => item.id),
        purposeStated: purposeStated.trim(),
      });
      const record = unwrap(payload) ?? {};
      const created = Array.isArray(record.created) ? record.created.filter(isRecord).length : chosen.length;
      const skipped = Array.isArray(record.skippedAttributeNames)
        ? record.skippedAttributeNames.filter((item): item is string => typeof item === "string")
        : [];
      setOutcome({
        ok: true,
        message: t("sent", { count: created }),
        detail: skipped.length ? t("skipped", { names: skipped.join(", ") }) : undefined,
      });
      setSelected(new Set());
      setPurposeStated("");
      announceRecordsChanged();
      void loadPending();
    } catch (cause) {
      setOutcome({ ok: false, message: errorText(cause, t("sendError")) });
    } finally {
      setSending(false);
    }
  }

  return (
    <section className="rounded-lg border border-rule bg-paper">
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
        className="flex w-full items-center gap-space-md px-space-lg py-space-md text-left"
      >
        <Icon name="rule" className="text-[20px] text-ink" />
        <span className="min-w-0 flex-1">
          <span className="block text-base font-semibold text-text">{t("title")}</span>
          <span className="block text-[0.8125rem] text-text-faint">{t("description")}</span>
        </span>
        <Icon name="expand_more" className={cn("text-[20px] text-text-faint transition-transform", open && "rotate-180")} />
      </button>

      {open ? (
        <form onSubmit={(event) => void submit(event)} className="flex flex-col gap-space-md border-t border-rule px-space-lg py-space-lg">
          {fromCaseId ? (
            <Link
              href={`/advisor/cases/${encodeURIComponent(fromCaseId)}`}
              className="inline-flex w-fit items-center gap-1 text-sm font-semibold text-ink hover:underline"
            >
              <Icon name="chevron_left" className="text-[18px]" />
              {t("backToCase")}
            </Link>
          ) : null}

          <div className="grid gap-space-md md:grid-cols-2">
            <div>
              <span className="mb-1.5 flex items-center gap-1 text-sm font-semibold text-text">
                {t("student")}
                <span aria-hidden className="text-red-ink">*</span>
              </span>
              <SearchPicker
                id="consent-request-student"
                source={studentSource}
                value={studentId}
                valueLabel={studentLabel || undefined}
                required
                placeholder={t("studentPlaceholder")}
                onChange={(value) => {
                  setStudentId(value);
                  setStudentLabel("");
                  setOutcome(null);
                }}
              />
              <span className="mt-1 block text-[0.8125rem] leading-5 text-text-faint">{t("studentHint")}</span>
            </div>
            <Field label={t("purpose")} required>
              <Select
                className="w-full"
                value={purposeId}
                required
                onChange={(event) => {
                  setPurposeId(event.target.value);
                  setOutcome(null);
                }}
              >
                <option value="">{t("choosePurpose")}</option>
                {purposes.map((purpose) => (
                  <option key={purpose.id} value={purpose.id}>
                    {purpose.name}
                  </option>
                ))}
              </Select>
            </Field>
          </div>

          <fieldset className="flex flex-col gap-space-sm">
            <legend className="mb-1.5 flex w-full items-center justify-between gap-space-sm text-sm font-semibold text-text">
              <span>
                {t("attributes")}
                <span aria-hidden className="ml-1 text-red-ink">*</span>
              </span>
              {askable.length > 1 ? (
                <button type="button" onClick={toggleAll} className="text-[0.8125rem] font-semibold text-ink hover:underline">
                  {chosen.length === askable.length ? t("clearAll") : t("selectAll")}
                </button>
              ) : null}
            </legend>
            {!purposeId ? (
              <p className="text-sm text-text-faint">{t("pickPurposeFirst")}</p>
            ) : attributesLoading ? (
              <p className="text-sm text-text-faint">{t("loadingAttributes")}</p>
            ) : attributes.length === 0 ? (
              <p className="text-sm text-text-faint">{t("noAttributes")}</p>
            ) : (
              <ul className="grid gap-space-sm sm:grid-cols-2">
                {attributes.map((item) => {
                  const pending = pendingIds.has(item.id);
                  const checked = !pending && selected.has(item.id);
                  return (
                    <li key={item.id}>
                      <label
                        className={cn(
                          "flex h-full cursor-pointer items-start gap-space-sm rounded-md border px-space-md py-space-sm",
                          checked ? "border-ink bg-ink-wash" : "border-rule hover:bg-paper-tint",
                          pending && "cursor-not-allowed opacity-70",
                        )}
                      >
                        <input
                          type="checkbox"
                          className="mt-0.5 size-4 accent-[#2142b8]"
                          checked={checked}
                          disabled={pending}
                          onChange={() => toggle(item.id)}
                        />
                        <span className="min-w-0">
                          <span className="block text-sm font-semibold text-text">{item.name}</span>
                          {pending ? (
                            <span className="block text-[0.75rem] text-status-attention-text">{t("alreadyPending")}</span>
                          ) : item.description ? (
                            <span className="block text-[0.75rem] text-text-muted">{item.description}</span>
                          ) : null}
                        </span>
                      </label>
                    </li>
                  );
                })}
              </ul>
            )}
          </fieldset>

          {chosen.length ? (
            <div className="flex flex-wrap items-center gap-space-sm" aria-label={t("chosen")}>
              <span className="text-[0.8125rem] font-semibold text-text-muted">{t("chosen")}</span>
              {chosen.map((item) => (
                <span
                  key={item.id}
                  className="inline-flex items-center gap-1 rounded-full border border-ink/30 bg-ink-wash py-0.5 pl-3 pr-1 text-[0.8125rem] font-semibold text-ink"
                >
                  {item.name}
                  <button
                    type="button"
                    onClick={() => toggle(item.id)}
                    aria-label={t("removeChip", { name: item.name })}
                    className="flex size-6 items-center justify-center rounded-full hover:bg-ink/10 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ink/30"
                  >
                    <Icon name="close" className="text-[16px]" />
                  </button>
                </span>
              ))}
            </div>
          ) : null}

          <Field label={t("reason")} hint={t("reasonHint")} required>
            <TextArea
              rows={3}
              value={purposeStated}
              required
              onChange={(event) => {
                setPurposeStated(event.target.value);
                setOutcome(null);
              }}
            />
          </Field>

          <div className="flex flex-wrap items-center gap-space-sm">
            <Button type="submit" icon="send" disabled={!canSend} loading={sending}>
              {t("send", { count: chosen.length })}
            </Button>
            <span className="text-[0.8125rem] text-text-faint">{t("sendHint")}</span>
          </div>

          {outcome ? (
            <Notice
              tone={outcome.ok ? "ontrack" : "urgent"}
              icon={outcome.ok ? "check_circle" : "error"}
              title={outcome.message}
            >
              {outcome.detail}
            </Notice>
          ) : null}
        </form>
      ) : null}
    </section>
  );
}
