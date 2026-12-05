"use client";

import { useCallback, useEffect, useState, type FormEvent } from "react";
import { useTranslations } from "next-intl";
import { ApiError } from "@/lib/api-contract";
import { clientApiGet, clientApiPost } from "@/lib/client-api";
import { cn } from "@/lib/cn";
import { formatDate } from "@/lib/format";
import { listOf, str, unwrap } from "@/components/case/case-api";
import { Button } from "@/components/ui/button";
import { controlClass } from "@/components/ui/field";
import { Icon } from "@/components/ui/icon";

const COMMENT_MAX = 1000;

interface Feedback {
  caseFeedbackId: string;
  caseId: string;
  categoryName: string;
  comment: string;
  createdAt: string;
  rating: number;
}

function toFeedback(record: Record<string, unknown>): Feedback {
  return {
    caseFeedbackId: str(record.caseFeedbackId),
    caseId: str(record.caseId),
    categoryName: str(record.categoryName),
    comment: str(record.comment),
    createdAt: str(record.createdAt),
    rating: Number(record.rating) || 0,
  };
}

/** Stars as text and icons; with onChange it is a 1-5 radio group. */
export function StarRating({
  value,
  onChange,
  size = "md",
  label,
}: {
  value: number;
  onChange?: (value: number) => void;
  size?: "sm" | "md";
  label: string;
}) {
  const [hover, setHover] = useState(0);
  const shown = hover || value;
  const iconClass = size === "sm" ? "text-[18px]" : "text-[30px]";
  if (!onChange) {
    return (
      <span className="inline-flex items-center gap-0.5" role="img" aria-label={label}>
        {[1, 2, 3, 4, 5].map((star) => (
          <Icon
            key={star}
            name="star"
            filled={star <= Math.round(value)}
            className={cn(iconClass, star <= Math.round(value) ? "text-[#c98a00]" : "text-rule-strong")}
          />
        ))}
      </span>
    );
  }
  return (
    <div role="radiogroup" aria-label={label} className="inline-flex items-center gap-1" onMouseLeave={() => setHover(0)}>
      {[1, 2, 3, 4, 5].map((star) => (
        <button
          key={star}
          type="button"
          role="radio"
          aria-checked={value === star}
          aria-label={`${star}/5`}
          onMouseEnter={() => setHover(star)}
          onFocus={() => setHover(star)}
          onBlur={() => setHover(0)}
          onClick={() => onChange(star)}
          className="flex h-11 w-11 items-center justify-center rounded-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ink/30"
        >
          <Icon
            name="star"
            filled={star <= shown}
            className={cn(iconClass, "transition-colors", star <= shown ? "text-[#c98a00]" : "text-rule-strong")}
          />
        </button>
      ))}
    </div>
  );
}

/** The ids of the cases the signed-in student has already rated (for the "Rate" badge in My requests). */
export function useRatedCaseIds(): Set<string> | null {
  const [rated, setRated] = useState<Set<string> | null>(null);
  useEffect(() => {
    let alive = true;
    clientApiGet<unknown>("CaseFeedbacks/me")
      .then((payload) => {
        if (alive) setRated(new Set(listOf(payload).map((record) => str(record.caseId))));
      })
      .catch(() => {
        if (alive) setRated(null);
      });
    return () => {
      alive = false;
    };
  }, []);
  return rated;
}

/**
 * EX19: once a case is closed, its student rates it once (1-5 stars and an
 * optional comment). Shown at the top of the student's case page; after
 * rating, the stars stay read-only. The advisor never sees who rated.
 */
export function StudentCaseFeedback({ caseId, advisorName }: { caseId: string; advisorName: string }) {
  const t = useTranslations("ui.feedback");
  const tw = useTranslations("workspace");
  const [existing, setExisting] = useState<Feedback | null>(null);
  const [loading, setLoading] = useState(true);
  const [rating, setRating] = useState(0);
  const [comment, setComment] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const payload = await clientApiGet<unknown>("CaseFeedbacks/me");
      const mine = listOf(payload).map(toFeedback).find((item) => item.caseId === caseId) ?? null;
      setExisting(mine);
    } catch {
      setExisting(null);
    } finally {
      setLoading(false);
    }
  }, [caseId]);

  useEffect(() => {
    const timer = window.setTimeout(() => void load(), 0);
    return () => window.clearTimeout(timer);
  }, [load]);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (rating < 1) {
      setError(t("chooseStars"));
      return;
    }
    setPending(true);
    setError("");
    try {
      const response = await clientApiPost<unknown>("CaseFeedbacks", { caseId, rating, comment: comment.trim() });
      const saved = unwrap(response);
      setExisting(saved ? toFeedback(saved) : { caseFeedbackId: "", caseId, categoryName: "", comment: comment.trim(), createdAt: new Date().toISOString(), rating });
    } catch (cause) {
      setError(cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : tw("apiErrorNetwork"));
    } finally {
      setPending(false);
    }
  }

  if (loading) return null;

  if (existing) {
    return (
      <section className="rounded-lg border border-rule bg-paper p-space-lg" aria-labelledby="case-feedback-title">
        <div className="flex flex-wrap items-center justify-between gap-space-md">
          <h2 id="case-feedback-title" className="text-base font-semibold text-text">{t("yourRating")}</h2>
          <span className="text-[0.8125rem] text-text-faint">{t("ratedOn", { date: formatDate(existing.createdAt) })}</span>
        </div>
        <div className="mt-space-sm flex items-center gap-space-sm">
          <StarRating value={existing.rating} label={t("starsLabel", { count: existing.rating })} />
          <span className="text-sm font-semibold text-text">{existing.rating}/5</span>
        </div>
        {existing.comment ? (
          <p className="mt-space-sm whitespace-pre-line text-[0.9375rem] leading-7 text-text">{existing.comment}</p>
        ) : null}
        <p className="mt-space-sm text-[0.8125rem] text-text-muted">{t("thanks")}</p>
      </section>
    );
  }

  return (
    <form
      onSubmit={submit}
      aria-labelledby="case-feedback-title"
      className="rounded-lg border border-ink/40 bg-ink-wash/40 p-space-lg"
    >
      <div className="flex items-start gap-space-md">
        <Icon name="reviews" className="mt-0.5 text-[24px] text-ink" />
        <div className="min-w-0 flex-1">
          <h2 id="case-feedback-title" className="text-base font-semibold text-text">{t("title")}</h2>
          <p className="mt-0.5 text-sm leading-6 text-text-muted">{t("description", { name: advisorName || t("yourAdvisor") })}</p>
          <div className="mt-space-sm flex flex-wrap items-center gap-space-sm">
            <StarRating value={rating} onChange={(value) => { setRating(value); setError(""); }} label={t("starsInput")} />
            <span className="text-sm text-text-muted">{rating ? t(`level${rating}` as "level1") : t("chooseStars")}</span>
          </div>
          <label htmlFor="case-feedback-comment" className="mb-1.5 mt-space-md block text-sm font-semibold text-text">
            {t("comment")}
          </label>
          <textarea
            id="case-feedback-comment"
            className={cn(controlClass, "min-h-24 w-full py-2.5 text-[0.9375rem] leading-6")}
            maxLength={COMMENT_MAX}
            placeholder={t("commentPlaceholder")}
            value={comment}
            onChange={(event) => setComment(event.target.value)}
          />
          <div className="mt-1 flex items-center justify-between gap-space-md">
            <p className="text-[0.8125rem] text-text-faint">{t("anonymousHint")}</p>
            <p className="font-mono text-[0.75rem] text-text-faint">{comment.length}/{COMMENT_MAX}</p>
          </div>
          {error ? <p role="alert" className="mt-space-sm text-sm text-red-ink">{error}</p> : null}
          <div className="mt-space-md flex justify-end">
            <Button type="submit" loading={pending} disabled={pending} icon="send">
              {t("submit")}
            </Button>
          </div>
        </div>
      </div>
    </form>
  );
}

/**
 * The advisor's own feedback (QC-239): the average rating and every rating
 * with its comment and category, never the student's name. Shown on My cases.
 */
export function AdvisorFeedbackSummary() {
  const t = useTranslations("ui.feedback");
  const [average, setAverage] = useState<number | null>(null);
  const [count, setCount] = useState(0);
  const [items, setItems] = useState<Feedback[]>([]);
  const [loaded, setLoaded] = useState(false);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    let alive = true;
    clientApiGet<unknown>("CaseFeedbacks/advisor-summary")
      .then((payload) => {
        if (!alive) return;
        const data = unwrap(payload);
        const value = data?.averageRating;
        setAverage(typeof value === "number" ? value : null);
        setCount(Number(data?.ratingCount) || 0);
        setItems(listOf(data?.feedbacks).map(toFeedback));
        setLoaded(true);
      })
      .catch(() => {
        if (alive) setLoaded(true);
      });
    return () => {
      alive = false;
    };
  }, []);

  if (!loaded) return null;

  return (
    <section className="mb-space-md rounded-lg border border-rule bg-paper-tint px-space-base py-space-md" aria-labelledby="advisor-feedback-title">
      <div className="flex flex-wrap items-center justify-between gap-space-md">
        <div className="flex flex-wrap items-center gap-space-md">
          <h2 id="advisor-feedback-title" className="text-sm font-semibold text-text">{t("myFeedback")}</h2>
          {count ? (
            <span className="inline-flex items-center gap-space-sm">
              <StarRating value={average ?? 0} size="sm" label={t("averageLabel", { average: (average ?? 0).toFixed(1) })} />
              <span className="text-sm font-semibold text-text">{(average ?? 0).toFixed(1)}</span>
              <span className="text-sm text-text-muted">{t("ratingCount", { count })}</span>
            </span>
          ) : (
            <span className="text-sm text-text-muted">{t("noRatings")}</span>
          )}
        </div>
        {count ? (
          <button
            type="button"
            aria-expanded={open}
            onClick={() => setOpen(!open)}
            className="flex min-h-9 items-center gap-1 text-sm font-semibold text-ink hover:underline"
          >
            <Icon name="expand_more" className={cn("text-[20px] transition-transform", open && "rotate-180")} />
            {open ? t("hideComments") : t("showComments")}
          </button>
        ) : null}
      </div>
      {open ? (
        <ul className="mt-space-sm flex flex-col divide-y divide-rule">
          {items.map((item) => (
            <li key={item.caseFeedbackId} className="py-space-sm">
              <div className="flex flex-wrap items-center gap-space-sm text-sm">
                <StarRating value={item.rating} size="sm" label={t("starsLabel", { count: item.rating })} />
                <span className="font-semibold text-text">{item.categoryName}</span>
                <span className="text-text-faint">{formatDate(item.createdAt)}</span>
              </div>
              <p className={cn("mt-1 whitespace-pre-line text-sm leading-6", item.comment ? "text-text" : "text-text-faint")}>
                {item.comment || t("noComment")}
              </p>
            </li>
          ))}
        </ul>
      ) : null}
      <p className="mt-1 text-[0.75rem] text-text-faint">{t("advisorPrivacyHint")}</p>
    </section>
  );
}
