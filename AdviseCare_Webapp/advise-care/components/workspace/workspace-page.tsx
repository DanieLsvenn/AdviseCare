import { Suspense } from "react";
import { getTranslations } from "next-intl/server";
import { ApiDownloadForm } from "@/components/workspace/api-download-form";
import {
  ApiWorkspace,
  type WorkspaceField,
} from "@/components/workspace/api-workspace";
import { StudentDataImportWorkflow } from "@/components/admin/student-data-import-workflow";
import { AccountImportWorkflow } from "@/components/admin/account-import-workflow";
import { AdvisorFeedbackSummary } from "@/components/case/case-feedback";
import { ConsentRequestForm } from "@/components/advisor/consent-request-form";
import { StudentConsentRequests } from "@/components/student/student-consent-requests";
import { StudentDataLedger } from "@/components/admin/student-data-ledger";
import { WorkspaceTabs } from "@/components/workspace/workspace-tabs";
import { SupportRequestForm } from "@/components/student/support-request-form";
import { PageHeader } from "@/components/ui/page-header";
import {
  getWorkspaceDefinitions,
  type WorkspaceScreen,
} from "@/components/workspace/workspace-definitions";

export async function WorkspacePage({
  screen,
  pathValues,
}: {
  screen: WorkspaceScreen;
  pathValues?: Record<string, unknown>;
}) {
  const t = await getTranslations("workspace");
  const definitions = getWorkspaceDefinitions(screen, t).map((definition) => {
    if (screen === "student.consent" && pathValues?.consentId) {
      return {
        ...definition,
        listPath: "Consents/me",
        create: undefined,
        recordFilter: {
          key: "consentId",
          value: String(pathValues.consentId),
        },
        pathValues,
      };
    }
    return { ...definition, pathValues };
  });

  // Student data: the import, then the ledger grouped by student (rows by term in a sheet)
  if (screen === "admin.studentData") {
    return (
      <div className="flex flex-col gap-space-lg">
        <PageHeader title={t("dataLedger")} description={t("dataLedgerDescription")} />
        <StudentDataImportWorkflow />
        <StudentDataLedger />
      </div>
    );
  }

  // Requests from advisors, grouped as they were sent: the student grants or denies each data attribute
  if (screen === "student.consentRequests") {
    return <StudentConsentRequests />;
  }

  // Consent history and the requests received sit behind tabs, so the second
  // list does not wait below the whole first one.
  if (screen === "steward.consents") {
    const tabLabels = [t("consentHistoryTab"), t("receivedRequestsTab")];
    return (
      <WorkspaceTabs
        title={definitions[0]?.title ?? t("consent")}
        tabs={definitions.map((definition, index) => ({
          label: tabLabels[index] ?? definition.title,
          definition,
        }))}
      />
    );
  }

  return (
    <div className="flex flex-col gap-space-lg">
      {screen === "student.support" ? <SupportRequestForm /> : null}
      {screen === "student.export" ? (
        <ApiDownloadForm
          title={t("export")}
          path="StudentData/me/export"
          fileName="advisecare-own-record.json"
        />
      ) : null}
      {screen === "steward.accessRecords" ? (
        <ApiDownloadForm
          title={t("export")}
          path="AccessLogs/processing-record/export"
          fileName="advisecare-processing-record"
          extensionFromQuery={{
            queryKey: "format",
            extensions: { csv: "csv" },
            fallback: "xlsx",
          }}
          fields={[
            {
              key: "studentId",
              label: t("student"),
              type: "search",
              optionsFrom: {
                path: "StudentProfiles/search",
                valueKey: "studentId",
                labelKeys: ["fullName"],
                detailKeys: ["studentCode", "email"],
                searchKeys: ["fullName", "studentCode"],
              },
            },
            textField(t, "fromDate", "date"),
            textField(t, "toDate", "date"),
            {
              key: "format",
              label: t("format"),
              type: "select",
              required: true,
              options: [
                { label: t("csv"), value: "csv" },
                { label: t("xlsx"), value: "xlsx" },
              ],
            },
          ]}
        />
      ) : null}
      {definitions.map((definition, index) => (
        <ApiWorkspace
          definition={index > 0 ? { ...definition, embedded: true } : definition}
          key={`${screen}:${definition.listPath}:${index}`}
          beforeList={index === 0 ? beforeList(screen) : undefined}
        />
      ))}
      {/* Reports and statistics: the figures first, under the page title; their exports follow. */}
      {screen === "head.reports" ? (
        <>
          <ApiDownloadForm
            title={t("caseReports")}
            path="Reports/cases/export"
            fileName="advisecare-cases"
            extensionFromQuery={{
              queryKey: "format",
              extensions: { csv: "csv", pdf: "pdf" },
              fallback: "xlsx",
            }}
            fields={reportFields(t)}
          />
          <ApiDownloadForm
            title={t("advisorWorkload")}
            path="Reports/caseload-closure/export"
            fileName="advisecare-caseload-closure"
            extensionFromQuery={{
              queryKey: "format",
              extensions: { csv: "csv", pdf: "pdf" },
              fallback: "xlsx",
            }}
            fields={reportFields(t)}
          />
        </>
      ) : null}
      {screen === "welfare.statistics" || screen === "head.statistics" ? (
        <ApiDownloadForm
          title={t("exportWelfareStatistics")}
          path="Statistics/welfare/export"
          fileName="advisecare-welfare-statistics"
          extensionFromQuery={{
            queryKey: "format",
            extensions: { csv: "csv", pdf: "pdf" },
            fallback: "xlsx",
          }}
          fields={[
            { key: "from", label: t("from"), type: "date", required: true },
            { key: "to", label: t("to"), type: "date", required: true },
            { key: "isByFaculty", label: t("isByFaculty"), type: "checkbox" },
            formatField(t),
          ]}
        />
      ) : null}
      {screen === "head.statistics" ? (
        <ApiDownloadForm
          title={t("exportCohortStatistics")}
          path="Statistics/cohort/export"
          fileName="advisecare-cohort-data"
          extensionFromQuery={{
            queryKey: "format",
            extensions: { csv: "csv", pdf: "pdf" },
            fallback: "xlsx",
          }}
          fields={[
            {
              key: "dataAttributeId",
              label: t("dataAttributeName"),
              type: "select",
              required: true,
              optionsFrom: { path: "DataAttributes", valueKey: "dataAttributeId", labelKeys: ["attributeName"], match: { status: "active" } },
            },
            {
              key: "termId",
              label: t("term"),
              type: "select",
              required: true,
              optionsFrom: { path: "AcademicTerms", valueKey: "termId", labelKeys: ["termName"] },
            },
            {
              key: "subjectId",
              label: t("subject"),
              type: "select",
              optionsFrom: { path: "Subjects", valueKey: "subjectId", labelKeys: ["subjectCode", "subjectName"] },
            },
            { key: "isByFaculty", label: t("isByFaculty"), type: "checkbox" },
            formatField(t),
          ]}
        />
      ) : null}
    </div>
  );
}

/** The import of a list's records sits between the list's title and the list. */
// Keyed: the element is passed from this server component into the client ApiWorkspace, which renders it among
// its own children; without a key React warns "Each child in a list should have a unique key prop" (DEF-03)
function beforeList(screen: WorkspaceScreen) {
  if (screen === "admin.accounts") return <AccountImportWorkflow key="before-list" />;
  if (screen === "advisor.caseload") return <AdvisorFeedbackSummary key="before-list" />;
  if (screen === "advisor.consentRequests") return <Suspense key="before-list" fallback={null}><ConsentRequestForm /></Suspense>;
  return undefined;
}

function textField(
  t: Awaited<ReturnType<typeof getTranslations<"workspace">>>,
  key: "fromDate" | "toDate",
  type: WorkspaceField["type"] = "text",
): WorkspaceField {
  return { key, label: t(key), type };
}

function formatField(
  t: Awaited<ReturnType<typeof getTranslations<"workspace">>>,
): WorkspaceField {
  return {
    key: "format",
    label: t("format"),
    type: "select",
    required: true,
    options: [
      { label: t("xlsx"), value: "xlsx" },
      { label: t("csv"), value: "csv" },
      { label: t("pdf"), value: "pdf" },
    ],
  };
}

function reportFields(
  t: Awaited<ReturnType<typeof getTranslations<"workspace">>>,
): WorkspaceField[] {
  return [
    { key: "from", label: t("from"), type: "date", required: true },
    { key: "to", label: t("to"), type: "date", required: true },
    // Excel, CSV and PDF, as the export API offers (UC-58, DEF-10)
    formatField(t),
  ];
}
