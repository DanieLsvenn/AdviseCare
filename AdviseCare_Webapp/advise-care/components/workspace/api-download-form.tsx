"use client";

import { useState, type FormEvent } from "react";
import { useTranslations } from "next-intl";
import { ApiError, type ApiQuery } from "@/lib/api-contract";
import { clientApiRequest } from "@/lib/client-api";
import { Button } from "@/components/ui/button";
import { Panel } from "@/components/ui/panel";
import {
  WorkspaceInput,
  type WorkspaceField,
} from "@/components/workspace/api-workspace";

export function ApiDownloadForm({
  title,
  path,
  fileName,
  extensionFromQuery,
  fields = [],
}: {
  title: string;
  path: string;
  fileName: string;
  extensionFromQuery?: {
    queryKey: string;
    extensions: Record<string, string>;
    fallback: string;
  };
  fields?: WorkspaceField[];
}) {
  const t = useTranslations("workspace");
  // A required choice with a fixed list (the file format) starts on its first option, so the form is
  // ready to download with the usual format instead of opening on an empty "—".
  const [values, setValues] = useState<Record<string, string | boolean>>(() =>
    Object.fromEntries(
      fields
        .filter((field) => field.type === "select" && field.required && !field.optionsFrom && field.options?.length)
        .map((field) => [field.key, field.options![0].value]),
    ),
  );
  const [pending, setPending] = useState(false);
  const [message, setMessage] = useState("");
  const [hasError, setHasError] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPending(true);
    setMessage("");

    try {
      const query: ApiQuery = {};
      for (const [key, value] of Object.entries(values)) {
        if (value !== "") query[key] = value;
      }

      const result = await clientApiRequest<unknown>(path, {
        method: "GET",
        query,
        redirectOnUnauthorized: true,
      });
      const blob =
        result instanceof Blob
          ? result
          : result === undefined
            ? new Blob([])
            : new Blob(
                [typeof result === "string" ? result : JSON.stringify(result, null, 2)],
                { type: "application/json;charset=utf-8" },
              );
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement("a");
      anchor.href = url;
      const extension = extensionFromQuery
        ? extensionFromQuery.extensions[
            String(query[extensionFromQuery.queryKey] ?? "")
          ] ?? extensionFromQuery.fallback
        : "";
      anchor.download = extension ? `${fileName}.${extension}` : fileName;
      anchor.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      setMessage(t("downloaded"));
      setHasError(false);
    } catch (error) {
      setMessage(downloadError(error, t));
      setHasError(true);
    } finally {
      setPending(false);
    }
  }

  return (
    <Panel className="p-space-lg">
      <h2 className="text-headline-sm font-semibold text-text">
        {title}
      </h2>
      <form className="mt-space-md grid gap-space-md sm:grid-cols-2" onSubmit={submit}>
        {/* Inputs fill the two columns; a checkbox (an option on the whole export) gets its own row under them. */}
        {[...fields.filter((field) => field.type !== "checkbox"), ...fields.filter((field) => field.type === "checkbox")].map((field) => {
          const input = (
            <WorkspaceInput
              field={field}
              key={field.key}
              onChange={(value) =>
                setValues((current) => ({
                  ...current,
                  [field.key]: value as string | boolean,
                }))
              }
              value={values[field.key] ?? ""}
            />
          );
          return field.type === "checkbox" ? (
            <div key={field.key} className="sm:col-span-2">
              {input}
            </div>
          ) : (
            input
          );
        })}
        <div className="flex flex-col items-start gap-space-sm sm:col-span-2">
          <Button disabled={pending} type="submit">
            {pending ? t("submitting") : t("download")}
          </Button>
          {message ? (
            <p
              aria-live="polite"
              className={
                hasError
                  ? "font-body-sm text-body-sm text-status-urgent-text"
                  : "font-body-sm text-body-sm text-status-ontrack-text"
              }
              role={hasError ? "alert" : "status"}
            >
              {message}
            </p>
          ) : null}
        </div>
      </form>
    </Panel>
  );
}

function downloadError(
  error: unknown,
  translate: (
    key:
      | "apiError400"
      | "apiError401"
      | "apiError403"
      | "apiError404"
      | "apiError409"
      | "apiError5xx"
      | "apiErrorNetwork",
  ) => string,
): string {
  if (!(error instanceof ApiError)) return translate("apiErrorNetwork");
  if (error.status === 400) return translate("apiError400");
  if (error.status === 401) return translate("apiError401");
  if (error.status === 403) return translate("apiError403");
  if (error.status === 404) return translate("apiError404");
  if (error.status === 409) return translate("apiError409");
  if (error.status >= 500) return translate("apiError5xx");
  return error.message;
}
