import { isRecord } from "@/lib/api-contract";

/** Fields of CaseResponse (AdviseCare.Application/Contracts/Responses/Case). */
export interface CaseRecord {
  caseId: string;
  studentId: string;
  studentName: string;
  studentCode: string;
  studentEmail: string;
  advisorId: string | null;
  advisorName: string;
  advisorEmail: string;
  openedBy: string;
  openedByName: string;
  subjectCode: string;
  subjectName: string;
  supportCategoryId: string;
  /** The purpose of the case category: what the student consents under for this case. */
  consentPurposeId: string;
  categoryName: string;
  supportType: string;
  requestReason: string;
  sharedAttributes: CaseSharedAttributeRecord[];
  openedAt: string;
  closedAt: string | null;
  currentStage: string;
  priority: string;
  /** low / moderate / high / critical; empty = not rated yet (set by the Programme Head) */
  severity: string;
  /** Advisors' take-on requests waiting for this case (matching queue only). */
  pendingTakeOnRequestCount: number;
  isAiHandled: boolean;
  status: string;
}

export interface StageHistoryRecord {
  caseStageHistoryId: string;
  changedBy: string;
  changedByName: string;
  reason: string;
  changedAt: string;
  fromStage: string;
  toStage: string;
}

export interface CaseNoteRecord {
  caseNoteId: string;
  authorId: string;
  authorName: string;
  noteText: string;
  createdAt: string;
  editedAt: string | null;
  isFinalized: boolean;
}

/** One data attribute the student shared with the request (CASE_ATTRIBUTE) and the student's note about it. */
export interface CaseSharedAttributeRecord {
  dataAttributeId: string;
  attributeName: string;
  shareReason: string;
  sharedAt: string;
}

/** One message of the case thread (CASEMESSAGES). */
export interface CaseMessageRecord {
  caseMessageId: string;
  caseId: string;
  authorId: string;
  authorFullName: string;
  authorRole: "student" | "advisor" | "ai";
  origin: "human" | "aiAssisted" | "ai";
  messageText: string;
  createdAt: string;
  attachments: CaseMessageAttachment[];
}

/** A file sent with a case message; downloaded through the API by the readers of the thread. */
export interface CaseMessageAttachment {
  caseMessageAttachmentId: string;
  fileName: string;
  contentType: string;
  fileSize: number;
}

export function str(value: unknown): string {
  return typeof value === "string" ? value : typeof value === "number" ? String(value) : "";
}

/** The API may wrap a record ({ data: … }) or return it bare. */
export function unwrap(payload: unknown): Record<string, unknown> | null {
  if (!isRecord(payload)) return null;
  for (const key of ["data", "result", "value"]) {
    if (isRecord(payload[key])) return payload[key] as Record<string, unknown>;
  }
  return payload;
}

export function listOf(payload: unknown): Record<string, unknown>[] {
  if (Array.isArray(payload)) return payload.filter(isRecord);
  if (!isRecord(payload)) return [];
  for (const key of ["items", "data", "results", "records", "value"]) {
    if (Array.isArray(payload[key])) return (payload[key] as unknown[]).filter(isRecord);
  }
  return [];
}

export function toCase(record: Record<string, unknown>): CaseRecord {
  return {
    caseId: str(record.caseId),
    studentId: str(record.studentId),
    studentName: str(record.studentName ?? record.studentFullName),
    studentCode: str(record.studentCode),
    studentEmail: str(record.studentEmail),
    consentPurposeId: str(record.consentPurposeId),
    advisorId: str(record.advisorId) || null,
    advisorName: str(record.advisorName ?? record.advisorFullName),
    advisorEmail: str(record.advisorEmail),
    openedBy: str(record.openedBy),
    openedByName: str(record.openedByName ?? record.openedByFullName),
    subjectCode: str(record.subjectCode),
    subjectName: str(record.subjectName),
    supportCategoryId: str(record.supportCategoryId),
    categoryName: str(record.categoryName),
    supportType: str(record.supportType),
    requestReason: str(record.requestReason),
    sharedAttributes: listOf(record.sharedAttributes).map((item) => ({
      dataAttributeId: str(item.dataAttributeId),
      attributeName: str(item.attributeName),
      shareReason: str(item.shareReason),
      sharedAt: str(item.sharedAt),
    })),
    openedAt: str(record.openedAt),
    closedAt: str(record.closedAt) || null,
    currentStage: str(record.currentStage),
    priority: str(record.priority),
    severity: str(record.severity),
    pendingTakeOnRequestCount: typeof record.pendingTakeOnRequestCount === "number" ? record.pendingTakeOnRequestCount : 0,
    isAiHandled: record.isAiHandled === true,
    status: str(record.status),
  };
}

export function toHistory(record: Record<string, unknown>): StageHistoryRecord {
  return {
    caseStageHistoryId: str(record.caseStageHistoryId),
    changedBy: str(record.changedBy),
    changedByName: str(record.changedByName),
    reason: str(record.reason),
    changedAt: str(record.changedAt),
    fromStage: str(record.fromStage),
    toStage: str(record.toStage),
  };
}

export function toNote(record: Record<string, unknown>): CaseNoteRecord {
  return {
    caseNoteId: str(record.caseNoteId),
    authorId: str(record.authorId),
    authorName: str(record.authorName),
    noteText: str(record.noteText),
    createdAt: str(record.createdAt),
    editedAt: str(record.editedAt) || null,
    isFinalized: record.isFinalized === true,
  };
}

export function toCaseMessage(record: Record<string, unknown>): CaseMessageRecord {
  return {
    caseMessageId: str(record.caseMessageId),
    caseId: str(record.caseId),
    authorId: str(record.authorId),
    authorFullName: str(record.authorFullName),
    authorRole: record.authorRole === "student" ? "student" : record.authorRole === "ai" ? "ai" : "advisor",
    origin: record.origin === "aiAssisted" || record.origin === "ai" ? record.origin : "human",
    messageText: str(record.messageText),
    createdAt: str(record.createdAt),
    attachments: listOf(record.attachments).map((item) => ({
      caseMessageAttachmentId: str(item.caseMessageAttachmentId),
      fileName: str(item.fileName),
      contentType: str(item.contentType),
      fileSize: typeof item.fileSize === "number" ? item.fileSize : 0,
    })),
  };
}

/** Oldest first, as a contact book is written. */
export function byDate<T>(items: T[], at: (item: T) => string): T[] {
  return [...items].sort((a, b) => at(a).localeCompare(at(b)));
}

export type SignerRole = "you" | "student" | "advisor" | "programmeHead" | undefined;

/**
 * Who signed a stage-history entry, from what the case itself tells us:
 * the student, the case's advisor, or the Programme Head (the only role
 * that can match a pending case). Unknown signers get no role rather than
 * a guessed one.
 */
export function signerRole(
  entry: StageHistoryRecord,
  record: CaseRecord,
  viewer: "student" | "staff",
): SignerRole {
  if (entry.changedBy && entry.changedBy === record.studentId) {
    return viewer === "student" ? "you" : "student";
  }
  if (entry.fromStage === "pending" && entry.toStage === "assigned") return "programmeHead";
  if (entry.changedBy && record.advisorId && entry.changedBy === record.advisorId) return "advisor";
  return undefined;
}

/**
 * A case someone else opened for the student (an advisor's outreach, or a case
 * opened from an indicator flag) waits in stage pending with its advisor until
 * the student accepts it. A case the student asked for has no advisor while
 * pending, so it never matches.
 */
export function isAwaitingStudent(record: Pick<CaseRecord, "advisorId" | "currentStage" | "status">): boolean {
  return Boolean(record.advisorId) && record.currentStage === "pending" && record.status !== "closed";
}
