"use client";

import { Fragment, useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import { useTranslations } from "next-intl";
import { ApiError, isRecord } from "@/lib/api-contract";
import { clientApiGet, clientApiRequest } from "@/lib/client-api";
import {
  byDate,
  listOf,
  toCaseMessage,
  unwrap,
  type CaseMessageAttachment,
  type CaseMessageRecord,
} from "@/components/case/case-api";
import { formatDateTime } from "@/lib/format";
import { Button } from "@/components/ui/button";
import { controlClass } from "@/components/ui/field";
import { Icon } from "@/components/ui/icon";
import { useConfirm } from "@/components/ui/confirm-dialog";
import { EmptyState, ErrorState, SkeletonRows } from "@/components/ui/states";
import { cn } from "@/lib/cn";

const MESSAGE_MAX = 1000;
// Same limits as the API (CaseMessageService): checked here first so a wrong file never travels.
const MAX_FILES = 5;
const MAX_FILE_BYTES = 10 * 1024 * 1024;
const MAX_AI_ATTACHMENT_BYTES = 10 * 1024 * 1024;
const FILE_TYPES = [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".csv", ".png", ".jpg", ".jpeg", ".gif", ".webp"];

/**
 * The case thread (CASEMESSAGES): the student of the case and its current
 * advisor both write here, oldest first; each message notifies the other side.
 * Messages cannot be edited or deleted, and nothing can be written while the
 * case is closed. Private case notes are never shown here.
 */
export function CaseMessages({
  caseId,
  viewerId,
  audience,
  canWrite,
  closed = false,
  waitingForAdvisor = false,
  awaitingStudent = false,
  aiHandled = false,
  readOnlyMessage,
  onSent,
  className = "",
}: {
  caseId: string;
  viewerId: string;
  audience: "student" | "staff";
  canWrite: boolean;
  closed?: boolean;
  waitingForAdvisor?: boolean;
  /** The case waits for the student to accept it: nobody writes until then. */
  awaitingStudent?: boolean;
  aiHandled?: boolean;
  readOnlyMessage?: string;
  onSent?: () => void | Promise<void>;
  className?: string;
}) {
  const t = useTranslations("ui.caseMessages");
  const [messages, setMessages] = useState<CaseMessageRecord[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState("");
  const [draft, setDraft] = useState("");
  const [saving, setSaving] = useState(false);
  const [submitError, setSubmitError] = useState("");
  const [statusMessage, setStatusMessage] = useState("");
  const [files, setFiles] = useState<File[]>([]);
  const [fileError, setFileError] = useState("");
  const [aiRequestId, setAiRequestId] = useState<string | null>(null);
  const [aiInstruction, setAiInstruction] = useState("");
  const [aiBusy, setAiBusy] = useState(false);
  const [aiError, setAiError] = useState("");
  const [summary, setSummary] = useState("");
  const [summaryBusy, setSummaryBusy] = useState(false);
  const [summaryError, setSummaryError] = useState("");
  const [summaryCopied, setSummaryCopied] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);
  const { confirm, element: confirmElement } = useConfirm();

  function addFiles(list: FileList | null) {
    if (!list?.length) return;
    const next = [...files];
    let problem = "";
    for (const file of Array.from(list)) {
      const extension = file.name.includes(".") ? file.name.slice(file.name.lastIndexOf(".")).toLowerCase() : "";
      if (!FILE_TYPES.includes(extension)) problem = t("fileTypeError", { name: file.name });
      else if (file.size === 0) problem = t("fileEmptyError", { name: file.name });
      else if (file.size > MAX_FILE_BYTES) problem = t("fileSizeError", { name: file.name });
      else if (next.length >= MAX_FILES) problem = t("fileCountError", { count: MAX_FILES });
      else if (!next.some((item) => item.name === file.name && item.size === file.size)) next.push(file);
    }
    setFiles(next);
    setFileError(problem);
    if (fileInput.current) fileInput.current.value = "";
  }

  const load = useCallback(async () => {
    setLoading(true);
    setLoadError("");
    try {
      const payload = await clientApiGet<unknown>("CaseMessages/search", { query: { caseId } });
      setMessages(byDate(listOf(payload).map(toCaseMessage), (item) => item.createdAt));
    } catch (cause) {
      setLoadError(
        cause instanceof ApiError && cause.status < 500 && cause.message ? cause.message : t("loadError"),
      );
    } finally {
      setLoading(false);
    }
  }, [caseId, t]);

  useEffect(() => {
    const timer = window.setTimeout(() => void load(), 0);
    return () => window.clearTimeout(timer);
  }, [load]);

  async function confirmExternalLink(url: string) {
    const accepted = await confirm({
      title: t("externalLinkTitle"),
      body: (
        <p>
          {t("externalLinkWarning")}{" "}
          <span className="mt-1 block break-all font-mono text-[0.75rem] text-text">{url}</span>
        </p>
      ),
      confirmLabel: t("externalLinkContinue"),
      cancelLabel: t("externalLinkCancel"),
      icon: "open_in_new",
    });
    if (accepted) window.open(url, "_blank", "noopener,noreferrer");
  }

  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const messageText = draft.trim();
    if (!messageText || saving || !canWrite) return;
    const consentedAiAttachments =
      audience === "student" &&
      aiHandled &&
      files.length > 0 &&
      new FormData(event.currentTarget).get("aiAttachmentConsent") === "on";
    if (consentedAiAttachments && files.reduce((total, file) => total + file.size, 0) > MAX_AI_ATTACHMENT_BYTES) {
      setSubmitError(t("aiAttachmentSizeError"));
      return;
    }

    setSaving(true);
    setSubmitError("");
    setStatusMessage("");
    try {
      const requestBody: Record<string, unknown> = { caseId, messageText };
      if (aiRequestId) requestBody.aiRequestId = aiRequestId;
      let body: FormData | Record<string, unknown> = requestBody;
      if (files.length) {
        const form = new FormData();
        form.append("caseId", caseId);
        form.append("messageText", messageText);
        if (aiRequestId) form.append("aiRequestId", aiRequestId);
        if (consentedAiAttachments) form.append("aiAttachmentConsent", "true");
        for (const file of files) form.append("files", file);
        body = form;
      }
      const payload = await clientApiRequest<unknown>(files.length ? "CaseMessages/with-files" : "CaseMessages", {
        method: "POST",
        body,
        redirectOnUnauthorized: true,
        ...(files.length ? { timeoutMs: 120_000 } : {}),
      });
      if (isRecord(payload) && payload.isSuccess === false) {
        throw new Error(typeof payload.message === "string" ? payload.message : t("sendError"));
      }
      const created = unwrap(payload);
      const message = created ? toCaseMessage(created) : null;
      if (!message?.caseMessageId) throw new Error(t("sendError"));
      setMessages((current) => byDate([...current, message], (item) => item.createdAt));
      setDraft("");
      setAiRequestId(null);
      setFiles([]);
      setFileError("");
      setStatusMessage(audience === "student" ? t("sentStudent") : t("sentAdvisor"));
      await load();
      await onSent?.();
    } catch (cause) {
      setSubmitError(
        cause instanceof ApiError && cause.status < 500 && cause.message
          ? cause.message
          : cause instanceof Error && !(cause instanceof ApiError)
            ? cause.message
            : t("sendError"),
      );
    } finally {
      setSaving(false);
    }
  }

  async function suggestReply() {
    if (aiBusy || saving || closed || audience !== "staff") return;
    setAiBusy(true);
    setAiError("");
    try {
      const payload = await clientApiRequest<unknown>("CaseMessages/ai/suggest-reply", {
        method: "POST",
        body: { caseId, instruction: aiInstruction.trim() },
        redirectOnUnauthorized: true,
        timeoutMs: 90_000,
      });
      const result = unwrap(payload);
      if (!result || typeof result.draftText !== "string" || typeof result.aiRequestId !== "string") {
        throw new Error(t("aiUnavailable"));
      }
      setDraft(result.draftText);
      setAiRequestId(result.aiRequestId);
      setStatusMessage(t("aiDraftReady"));
    } catch (cause) {
      setAiError(cause instanceof ApiError && cause.status === 503 ? t("aiUnavailable") : t("aiError"));
    } finally {
      setAiBusy(false);
    }
  }

  async function summarizeThread() {
    if (summaryBusy || closed || audience !== "staff") return;
    setSummaryBusy(true);
    setSummaryError("");
    setSummaryCopied(false);
    setSummary("");
    try {
      const payload = await clientApiRequest<unknown>("CaseMessages/ai/summary", {
        method: "POST",
        body: { caseId },
        redirectOnUnauthorized: true,
        timeoutMs: 90_000,
      });
      const result = unwrap(payload);
      if (!result || typeof result.summaryText !== "string") throw new Error(t("aiUnavailable"));
      setSummary(result.summaryText);
    } catch (cause) {
      setSummaryError(cause instanceof ApiError && cause.status === 503 ? t("aiUnavailable") : t("aiError"));
    } finally {
      setSummaryBusy(false);
    }
  }

  async function copySummary() {
    try {
      await navigator.clipboard.writeText(summary);
      setSummaryCopied(true);
      setSummaryError("");
    } catch {
      setSummaryError(t("copyError"));
    }
  }

  const readOnlyHint = closed
    ? t("closedHint")
    : awaitingStudent
      ? t(audience === "student" ? "awaitingStudentHint" : "awaitingStudentStaffHint")
      : waitingForAdvisor
      ? t("waitingHint")
      : audience === "staff" && !canWrite
        ? readOnlyMessage ?? t("readOnlyHint")
        : "";

  return (
    <section className={cn("rounded-lg border border-rule bg-paper p-space-lg", className)}>
      <div className="mb-space-md flex items-start gap-space-sm">
        <Icon name="forum" className="mt-0.5 text-[20px] text-ink" />
        <div>
          <h2 className="text-base font-semibold text-text">{t("title")}</h2>
          <p className="mt-1 text-[0.8125rem] leading-5 text-text-muted">
            {audience === "student" ? t(aiHandled ? "studentAiIntro" : "studentIntro") : t("staffIntro")}
          </p>
        </div>
      </div>

      {loading ? (
        <div className="rounded-md border border-rule">
          <SkeletonRows rows={2} columns={2} label={t("loading")} />
        </div>
      ) : loadError ? (
        <ErrorState
          title={loadError}
          action={
            <Button size="sm" variant="secondary" onClick={() => void load()}>
              {t("retry")}
            </Button>
          }
        />
      ) : messages.length ? (
        <ol className="flex flex-col gap-space-sm" aria-label={t("title")}>
          {messages.map((message) => {
            const mine = message.authorId === viewerId;
            return (
              <li
                key={message.caseMessageId}
                className={cn(
                  "max-w-[92%] rounded-md border p-space-base",
                  mine ? "self-end border-ink/30 bg-paper-tint" : "self-start border-rule bg-paper",
                )}
              >
                <div className="flex flex-wrap items-baseline justify-between gap-x-space-md gap-y-1">
                  <p className="text-sm font-semibold text-text">
                    {mine ? t("you") : message.authorFullName || t(message.authorRole === "student" ? "studentLabel" : "advisorLabel")}
                    <span className="ml-space-sm text-[0.75rem] font-normal text-text-faint">
                      {t(message.authorRole === "student" ? "studentLabel" : message.authorRole === "ai" ? "aiLabel" : "advisorLabel")}
                    </span>
                    {message.origin === "aiAssisted" ? (
                      <span className="ml-space-sm rounded border border-ink/20 px-1.5 py-0.5 text-[0.7rem] font-normal text-text-muted">
                        {t("aiAssisted")}
                      </span>
                    ) : null}
                    {message.origin === "ai" ? (
                      <span className="ml-space-sm rounded border border-ink/20 px-1.5 py-0.5 text-[0.7rem] font-normal text-text-muted">
                        {t("aiLabel")}
                      </span>
                    ) : null}
                  </p>
                  <time dateTime={message.createdAt} className="font-mono text-[0.75rem] text-text-faint">
                    {formatDateTime(message.createdAt)}
                  </time>
                </div>
                <p className="mt-space-sm whitespace-pre-wrap break-words text-sm leading-6 text-text">
                  {renderMessage(
                    message.messageText,
                    audience === "student" && message.origin === "ai"
                      ? (url) => void confirmExternalLink(url)
                      : undefined,
                  )}
                </p>
                {message.attachments.length ? (
                  <ul className="mt-space-sm flex flex-wrap gap-1.5" aria-label={t("attachments")}>
                    {message.attachments.map((file) => (
                      <li key={file.caseMessageAttachmentId}>
                        <AttachmentLink file={file} downloadLabel={t("download")} />
                      </li>
                    ))}
                  </ul>
                ) : null}
              </li>
            );
          })}
        </ol>
      ) : (
        <EmptyState icon="forum" title={t("empty")}>
          {audience === "student" ? t("emptyStudentHint") : t("emptyStaffHint")}
        </EmptyState>
      )}

      {audience === "staff" && summary ? (
        <aside className="mt-space-md rounded-md border border-rule bg-paper-tint p-space-base" aria-label={t("summaryTitle")}>
          <div className="flex flex-wrap items-center justify-between gap-space-sm">
            <h3 className="text-sm font-semibold text-text">{t("summaryTitle")}</h3>
            <Button size="sm" variant="secondary" onClick={() => void copySummary()}>
              {summaryCopied ? t("copied") : t("copySummary")}
            </Button>
          </div>
          <p className="mt-space-sm whitespace-pre-wrap text-sm leading-6 text-text">{summary}</p>
          {summaryError ? <p role="alert" className="mt-space-sm text-[0.8125rem] text-red-ink">{summaryError}</p> : null}
        </aside>
      ) : null}

      {canWrite ? (
        <form onSubmit={send} className="mt-space-md border-t border-rule pt-space-md">
          <label htmlFor={`case-message-${caseId}`} className="mb-1.5 block text-sm font-semibold text-text">
            {audience === "student" ? t("sendLabelStudent") : t("sendLabelAdvisor")}
          </label>
          <textarea
            id={`case-message-${caseId}`}
            className={`${controlClass} min-h-24 w-full py-2 leading-6`}
            maxLength={MESSAGE_MAX}
            placeholder={audience === "student" ? t("placeholderStudent") : t("placeholderAdvisor")}
            value={draft}
            onChange={(event) => setDraft(event.target.value)}
            required
          />
          {audience === "staff" ? (
            <label className="mt-space-sm block text-[0.8125rem] text-text-muted">
              {t("aiInstruction")}
              <input
                className={`${controlClass} mt-1 w-full`}
                maxLength={300}
                value={aiInstruction}
                onChange={(event) => setAiInstruction(event.target.value)}
                placeholder={t("aiInstructionPlaceholder")}
              />
            </label>
          ) : null}
          <div className="mt-space-sm flex flex-wrap items-center gap-space-sm">
            <input
              ref={fileInput}
              id={`case-message-files-${caseId}`}
              type="file"
              multiple
              accept={FILE_TYPES.join(",")}
              className="sr-only"
              onChange={(event) => addFiles(event.target.files)}
            />
            <Button
              size="sm"
              variant="secondary"
              icon="attach_file"
              disabled={files.length >= MAX_FILES || saving}
              onClick={() => fileInput.current?.click()}
            >
              {t("attach")}
            </Button>
            <span className="text-[0.75rem] text-text-faint">{t("attachHint", { count: MAX_FILES })}</span>
          </div>
          {files.length ? (
            <ul className="mt-space-sm flex flex-wrap gap-1.5" aria-label={t("attachments")}>
              {files.map((file, index) => (
                <li
                  key={`${file.name}-${file.size}`}
                  className="inline-flex items-center gap-1.5 rounded-md border border-rule bg-paper-tint py-1 pl-2 pr-1 text-[0.8125rem] text-text"
                >
                  <Icon name={fileIcon(file.name)} className="text-[16px] text-text-faint" />
                  <span className="max-w-56 truncate">{file.name}</span>
                  <span className="font-mono text-[0.75rem] text-text-faint">{formatSize(file.size)}</span>
                  <button
                    type="button"
                    aria-label={`${t("removeFile")} ${file.name}`}
                    title={t("removeFile")}
                    onClick={() => {
                      setFiles(files.filter((_, position) => position !== index));
                    }}
                    className="inline-flex size-6 items-center justify-center rounded text-text-faint hover:bg-status-urgent-surface hover:text-red-ink"
                  >
                    <Icon name="close" className="text-[16px]" />
                  </button>
                </li>
              ))}
            </ul>
          ) : null}
          {audience === "student" && aiHandled && files.length ? (
            <div
              key={`${caseId}:${files.map((file) => `${file.name}:${file.size}`).join("|")}`}
              className="mt-space-sm rounded-md border border-rule bg-paper-tint p-space-sm"
            >
              <label className="flex items-start gap-2 text-[0.8125rem] leading-5 text-text">
                <input
                  type="checkbox"
                  name="aiAttachmentConsent"
                  className="mt-1"
                />
                <span>{t("aiAttachmentConsent")}</span>
              </label>
              <p className="mt-1 pl-6 text-[0.75rem] leading-5 text-text-muted">{t("aiAttachmentHint")}</p>
            </div>
          ) : null}
          {fileError ? (
            <p role="alert" className="mt-1 text-[0.8125rem] text-red-ink">{fileError}</p>
          ) : null}
          <div className="mt-space-sm flex flex-wrap items-center justify-between gap-space-sm">
            <p aria-live="polite" className="text-[0.8125rem] text-text-faint">
              {submitError || aiError || statusMessage || t("limitHint")}
              <span className="ml-space-sm font-mono">
                {draft.length}/{MESSAGE_MAX}
              </span>
            </p>
            <div className="flex flex-wrap gap-space-sm">
              {audience === "staff" ? (
                <>
                  <Button type="button" size="sm" variant="secondary" loading={aiBusy} disabled={saving || closed} onClick={() => void suggestReply()}>
                    {t("suggestReply")}
                  </Button>
                  <Button type="button" size="sm" variant="secondary" loading={summaryBusy} disabled={closed} onClick={() => void summarizeThread()}>
                    {t("summarize")}
                  </Button>
                </>
              ) : null}
              <Button type="submit" loading={saving} disabled={!draft.trim()} icon="send">
                {t("send")}
              </Button>
            </div>
          </div>
          {summaryError && !summary ? <p role="alert" className="mt-space-sm text-[0.8125rem] text-red-ink">{summaryError}</p> : null}
        </form>
      ) : readOnlyHint ? (
        <p className="mt-space-md border-t border-rule pt-space-md text-[0.8125rem] leading-5 text-text-muted">
          {readOnlyHint}
        </p>
      ) : null}
      {confirmElement}
    </section>
  );
}

function AttachmentLink({ file, downloadLabel }: { file: CaseMessageAttachment; downloadLabel: string }) {
  return (
    <a
      href={`/api/CaseMessages/attachments/${encodeURIComponent(file.caseMessageAttachmentId)}`}
      download={file.fileName}
      title={`${downloadLabel}: ${file.fileName}`}
      className="inline-flex items-center gap-1.5 rounded-md border border-rule bg-paper px-2 py-1 text-[0.8125rem] text-ink hover:border-ink hover:bg-ink-wash"
    >
      <Icon name={fileIcon(file.fileName)} className="text-[16px]" />
      <span className="max-w-56 truncate">{file.fileName}</span>
      <span className="font-mono text-[0.75rem] text-text-faint">{formatSize(file.fileSize)}</span>
    </a>
  );
}

function fileIcon(name: string): string {
  const lower = name.toLowerCase();
  if (/\.(png|jpe?g|gif|webp)$/.test(lower)) return "image";
  if (/\.(xlsx?|csv)$/.test(lower)) return "table_chart";
  if (/\.pdf$/.test(lower)) return "picture_as_pdf";
  return "description";
}

function formatSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${Math.round(bytes / 1024)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function renderMessage(message: string, onExternalLink?: (url: string) => void) {
  const parts = message.split(/(https?:\/\/[^\s]+)/g);
  return parts.map((part, index) =>
    /^https?:\/\//i.test(part) ? (
      <Fragment key={`${index}-${part}`}>
        <a
          href={part}
          target="_blank"
          rel="noopener noreferrer"
          onClick={onExternalLink ? (event) => {
            event.preventDefault();
            onExternalLink(part);
          } : undefined}
          className="break-all text-ink underline underline-offset-2"
        >
          {part}
        </a>
      </Fragment>
    ) : (
      <Fragment key={`${index}-${part}`}>{part}</Fragment>
    ),
  );
}
