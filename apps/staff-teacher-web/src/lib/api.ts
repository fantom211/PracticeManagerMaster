import type {
  AssessmentInfo,
  AssignmentDto,
  DeadlineDto,
  DocumentVersion,
  InternshipDetailResponse,
  InternshipStageDto,
  ProblemStageDto,
  StageDocumentDto,
  TaskItem,
  TeacherAssignmentInput,
  TeacherAssignmentItem,
  TeacherCommentDto,
  TeacherDashboardResponse,
  TeacherDocumentDetail,
  TeacherDocumentItem,
  TeacherNotificationItem,
  TeacherPracticeSummary,
  TeacherPracticesResponse,
  TeacherStudentSummary,
  TeacherProfile,
} from "./types";

/* ------------------------------------------------------------------ */
/* HTTP layer                                                          */
/* ------------------------------------------------------------------ */

export class ApiRequestError extends Error {
  readonly status: number;
  readonly body: unknown;

  constructor(status: number, message: string, body: unknown = null) {
    super(message);
    this.name = "ApiRequestError";
    this.status = status;
    this.body = body;
  }
}

function headersFor(init?: RequestInit): HeadersInit | undefined {
  if (!init?.body || init.body instanceof FormData) return init?.headers;
  return { "Content-Type": "application/json", ...init?.headers };
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response;
  try {
    response = await fetch(path, { ...init, headers: headersFor(init), credentials: "same-origin", cache: "no-store" });
  } catch {
    throw new ApiRequestError(0, "Не удалось связаться с сервисом учебной части. Проверьте, что Staff API запущен.");
  }

  if (!response.ok) {
    let body: unknown = null;
    try {
      body = await response.json();
    } catch {
      // Non-JSON error response — fall back to the generic message.
    }
    const parsed = (body ?? {}) as { detail?: string; title?: string };
    const message = parsed.detail ?? parsed.title ?? `Ошибка запроса (${response.status}).`;
    throw new ApiRequestError(response.status, message, body);
  }

  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

export async function fetchBlob(path: string): Promise<Blob> {
  let response: Response;
  try {
    response = await fetch(path, { credentials: "same-origin" });
  } catch {
    throw new ApiRequestError(0, "Не удалось связаться с сервисом учебной части.");
  }
  if (!response.ok) {
    throw new ApiRequestError(response.status, `Ошибка загрузки файла (${response.status}).`);
  }
  return response.blob();
}

/* ------------------------------------------------------------------ */
/* Raw Staff API DTOs (POST /api/v1, JSON camelCase)                   */
/* ------------------------------------------------------------------ */

type Paged<T> = { items: T[]; page: number; pageSize: number; total: number };

type RawUser = {
  id: string;
  email: string;
  displayName: string;
  role: string;
  teacherId: string | null;
};

type RawTeacher = {
  id: string;
  lastName: string;
  firstName: string;
  middleName: string | null;
  position: string | null;
  phone: string | null;
  email: string | null;
};

type RawPractice = {
  id: string;
  groupId: string;
  teacherId: string | null;
  practiceTypeId: string | null;
  name: string;
  professionalModule: string | null;
  course: number | null;
  hours: number | null;
  startDate: string;
  endDate: string;
  status: string;
  createdAt: string;
  curriculumPracticeId: string | null;
  academicYear: string | null;
};

type RawStage = {
  id: string;
  practiceId: string;
  order: number;
  name: string;
  description: string | null;
  plannedStart: string | null;
  plannedEnd: string | null;
  plannedHours?: number | null;
  course?: number | null;
  semester?: number | null;
};

type RawPracticeDetail = {
  practice: RawPractice;
  stages: RawStage[];
  participantCount: number;
};

type DocumentCounts = {
  total: number;
  accepted: number;
  submitted: number;
  returned: number;
  draft: number;
  notUploaded: number;
};

type RawParticipantListItem = {
  id: string;
  student: { id: string; fullName: string; groupId: string } | null;
  organization: { id: string; name: string } | null;
  externalSupervisorName: string | null;
  externalSupervisorPosition: string | null;
  status: string;
  statusLabel: string;
  currentStageId?: string | null;
  currentStageName?: string | null;
  progressPercent: number;
  documents: DocumentCounts;
};

type RawParticipantDetail = {
  id: string;
  practiceId: string;
  student: { id: string; fullName: string; group: string | null } | null;
  organization: { id: string; name: string } | null;
  placeType: string | null;
  externalSupervisor: { fullName: string | null; position: string | null; phone: string | null };
  status: string;
  statusLabel: string;
  progressPercent: number;
  currentStage: { id: string; name: string; status: string } | null;
  stages: { id: string; stageId: string; name: string; status: string; completedAt: string | null }[];
  tasks: { total: number; submitted: number; accepted: number };
  documents: DocumentCounts;
  assessment: RawAssessment | null;
};

type RawDocument = {
  id: string;
  participantId: string;
  templateId: string | null;
  documentTypeId: string;
  practiceStageId?: string | null;
  name: string;
  status: string;
  printStatus?: string;
  content: string | null;
  currentVersionId: string | null;
  currentVersionNumber?: number;
  dueDate?: string | null;
  isRequired?: boolean;
  createdAt: string;
  updatedAt: string;
  reviewedAt: string | null;
  reviewedByUserId: string | null;
};

type RawStageRequirement = {
  id: string;
  documentTypeId: string;
  name: string;
  isRequired: boolean;
  order: number;
  stageOrder: number | null;
  stageId: string | null;
  stageName: string | null;
  stageCode: string | null;
};

type RawDocumentVersion = {
  id: string;
  documentId: string;
  versionNumber: number;
  fileName: string;
  filePath: string;
  contentType: string;
  sizeBytes: number;
  sha256: string | null;
  source: string;
  teacherComment: string | null;
  createdAt: string;
  reviewedByUserId: string | null;
};

type RawDocumentReview = {
  id: string;
  documentId: string;
  documentVersionId: string;
  reviewerUserId: string;
  decision: string;
  comment: string | null;
  createdAt: string;
};

type RawDocumentDetail = {
  document: RawDocument;
  versions: RawDocumentVersion[];
  reviews: RawDocumentReview[];
  statusLabel: string;
  allowedActions: { review: boolean; upload: boolean; download: boolean };
};

type RawTask = {
  id: string;
  participantId: string | null;
  practiceId: string | null;
  title: string;
  description: string | null;
  deadline: string | null;
  status: string;
  teacherComment: string | null;
  isGroup: boolean;
  createdAt: string;
  groupTaskId: string | null;
  reviewedAt: string | null;
  reviewedByUserId: string | null;
};

type RawAssessment = {
  id: string;
  participantId: string;
  teacherId: string | null;
  grade: string | null;
  result: string;
  comment: string | null;
  assessedAt: string | null;
};

type RawDeadlines = {
  tasks: { id: string; title: string; deadline: string; status: string; participantId: string }[];
  documents: { id: string; name: string; dueDate: string; status: string; participantId: string; practiceStageId: string | null }[];
  practices: { id: string; name: string; date: string; status: string }[];
};

type ParticipantRef = {
  id: string;
  studentName: string;
  groupId: string | null;
  practice: RawPractice;
  organizationName: string | null;
  status: string;
  statusLabel: string;
  progressPercent: number;
  documents: DocumentCounts;
};

type RawAssignment = {
  id: string;
  participantId: string;
  templateId: string;
  title: string;
  instructorContent: string;
  requirements: string;
  templateVersion: number;
  assignedAt: string;
  completedTasks: string | null;
  acquiredSkills: string | null;
  didacticUnits: string | null;
  reportUpdatedAt: string | null;
  reportSubmittedAt: string | null;
  reviewDecision: string | null;
  reviewComment: string | null;
};

type WorkspaceContext = {
  practices: RawPractice[];
  practiceById: Map<string, RawPractice>;
  participantsByPractice: Map<string, RawParticipantListItem[]>;
  participantById: Map<string, ParticipantRef>;
  stageById: Map<string, RawStage>;
};

/* ------------------------------------------------------------------ */
/* Status labels (backend serializes enums as camelCase strings)       */
/* ------------------------------------------------------------------ */

const documentLabels: Record<string, string> = {
  notUploaded: "Не загружен",
  draft: "Черновик",
  submitted: "На проверке",
  returned: "Возвращён на доработку",
  accepted: "Принят",
};

const printLabels: Record<string, string> = {
  notRequired: "Не требуется",
  notSubmitted: "Не сдан",
  submitted: "На проверке",
  accepted: "Принят",
  returned: "Возвращён",
};

const participantLabels: Record<string, string> = {
  assigned: "Назначен",
  notStarted: "Не начат",
  inProgress: "В процессе",
  completed: "Завершён",
  failed: "Не сдал",
};

const taskLabels: Record<string, string> = {
  assigned: "Назначено",
  inProgress: "В процессе",
  submitted: "На проверке",
  accepted: "Принято",
  returned: "Возвращено",
};

const practiceLabels: Record<string, string> = {
  draft: "Черновик",
  planned: "Запланирована",
  active: "Идёт",
  completed: "Завершена",
  cancelled: "Отменена",
};

const stageLabels: Record<string, string> = {
  notStarted: "Не начат",
  inProgress: "В процессе",
  completed: "Завершён",
};

const resultLabels: Record<string, string> = {
  notAssessed: "Не аттестован",
  passed: "Аттестован",
  failed: "Не сдал",
};

const sourceLabels: Record<string, string> = {
  seed: "Исходная версия",
  generated: "Сгенерирована",
  uploaded: "Загружена студентом",
};

function label(map: Record<string, string>, key: string | null | undefined, fallback = "—"): string {
  if (!key) return fallback;
  return map[key] ?? key;
}

function moduleCodeOf(professionalModule: string | null): string {
  if (!professionalModule) return "—";
  const match = professionalModule.match(/^[А-ЯA-Z]{1,4}\.?\s?\d{1,2}/);
  return match ? match[0].replace(/\s/g, "") : professionalModule;
}

function moduleNameOf(professionalModule: string | null): string {
  if (!professionalModule) return "";
  const code = moduleCodeOf(professionalModule);
  return professionalModule.slice(code.length).trim() || professionalModule;
}

function daysLeft(date: string): number {
  const today = new Date();
  today.setHours(0, 0, 0, 0);
  const target = new Date(`${date}T00:00:00`);
  return Math.round((target.getTime() - today.getTime()) / 86_400_000);
}

function sum(values: number[]): number {
  return values.reduce((total, value) => total + value, 0);
}

/* ------------------------------------------------------------------ */
/* Workspace context (teacher-scoped practices + participants)         */
/* ------------------------------------------------------------------ */

let contextPromise: Promise<WorkspaceContext> | null = null;
const groupNames = new Map<string, string>();
const practiceTypeNames = new Map<string, string>();

function resetContext(): void {
  contextPromise = null;
}

async function loadContext(force = false): Promise<WorkspaceContext> {
  if (!contextPromise || force) contextPromise = buildContext();
  return contextPromise;
}

async function buildContext(): Promise<WorkspaceContext> {
  const practices = (await request<Paged<RawPractice>>("/api/v1/practices?pageSize=100")).items;
  const participantsByPractice = new Map<string, RawParticipantListItem[]>();
  const participantById = new Map<string, ParticipantRef>();
  const stageById = new Map<string, RawStage>();

  await Promise.all(
    practices.map(async (practice) => {
      try {
        const page = await request<Paged<RawParticipantListItem>>(
          `/api/v1/practices/${practice.id}/participants?pageSize=100`,
        );
        participantsByPractice.set(practice.id, page.items);
        for (const item of page.items) {
          participantById.set(item.id, {
            id: item.id,
            studentName: item.student?.fullName ?? "Студент",
            groupId: item.student?.groupId ?? null,
            practice,
            organizationName: item.organization?.name ?? null,
            status: item.status,
            statusLabel: item.statusLabel,
            progressPercent: item.progressPercent,
            documents: item.documents,
          });
        }
      } catch {
        participantsByPractice.set(practice.id, []);
      }
      try {
        const detail = await request<RawPracticeDetail>(`/api/v1/practices/${practice.id}`);
        for (const stage of detail.stages) stageById.set(stage.id, stage);
      } catch {
        // Stage metadata is optional for the list; detail pages request it directly.
      }
    }),
  );

  return {
    practices,
    practiceById: new Map(practices.map((practice) => [practice.id, practice])),
    participantsByPractice,
    participantById,
    stageById,
  };
}

async function groupName(groupId: string | null): Promise<string> {
  if (!groupId) return "—";
  const cached = groupNames.get(groupId);
  if (cached) return cached;
  try {
    const group = await request<{ id: string; name: string }>(`/api/v1/groups/${groupId}`);
    groupNames.set(groupId, group.name);
    return group.name;
  } catch {
    return "—";
  }
}

async function practiceTypeName(practiceTypeId: string | null): Promise<string> {
  if (!practiceTypeId) return "";
  const cached = practiceTypeNames.get(practiceTypeId);
  if (cached) return cached;
  try {
    const type = await request<{ id: string; name: string }>(`/api/v1/practice-types/${practiceTypeId}`);
    practiceTypeNames.set(practiceTypeId, type.name);
    return type.name;
  } catch {
    return "";
  }
}

async function buildPracticeSummaries(context: WorkspaceContext): Promise<TeacherPracticeSummary[]> {
  return Promise.all(
    context.practices.map(async (practice) => {
      const participants = context.participantsByPractice.get(practice.id) ?? [];
      let stages: RawStage[] = [];
      try {
        stages = (await request<RawPracticeDetail>(`/api/v1/practices/${practice.id}`)).stages;
      } catch {
        stages = [];
      }
      const progressPercent = participants.length
        ? Math.round(sum(participants.map((participant) => participant.progressPercent)) / participants.length)
        : 0;
      const stagesTotal = stages.length;
      const typeName = await practiceTypeName(practice.practiceTypeId);
      return {
        teacherPracticeId: practice.id,
        participantIds: participants.map((participant) => participant.id),
        practiceName: practice.name,
        practiceType: typeName,
        professionalModule: practice.professionalModule ?? "",
        moduleCode: moduleCodeOf(practice.professionalModule),
        moduleName: moduleNameOf(practice.professionalModule),
        specialtyCode: "",
        specialtyName: "",
        dateStart: practice.startDate,
        dateEnd: practice.endDate,
        organization: participants.find((participant) => participant.organization)?.organization?.name ?? "—",
        status: practice.status,
        statusLabel: label(practiceLabels, practice.status),
        studentsTotal: participants.length,
        studentsInProgress: participants.filter((participant) => participant.status === "inProgress").length,
        documentsAwaitingReview: sum(participants.map((participant) => participant.documents.submitted)),
        documentsAccepted: sum(participants.map((participant) => participant.documents.accepted)),
        documentsReturned: sum(participants.map((participant) => participant.documents.returned)),
        stagesTotal,
        stagesCompleted:
          stagesTotal === 0 ? 0 : Math.round((progressPercent / 100) * stagesTotal),
        stagesProblem: 0,
        progressPercent,
      } satisfies TeacherPracticeSummary;
    }),
  );
}

/* ------------------------------------------------------------------ */
/* Mappers                                                             */
/* ------------------------------------------------------------------ */

function toDocumentItem(document: RawDocument, context: WorkspaceContext): TeacherDocumentItem {
  const ref = context.participantById.get(document.participantId);
  return {
    documentId: document.id,
    participantId: document.participantId,
    studentName: ref?.studentName ?? "Студент",
    practiceName: ref?.practice.name ?? "Практика",
    moduleCode: moduleCodeOf(ref?.practice.professionalModule ?? null),
    stageName: context.stageById.get(document.practiceStageId ?? "")?.name ?? null,
    typeCode: document.documentTypeId,
    typeName: document.name,
    status: document.status,
    statusLabel: label(documentLabels, document.status),
    electronicStatus: document.status,
    electronicStatusLabel: label(documentLabels, document.status),
    printStatus: document.printStatus ?? "notRequired",
    printStatusLabel: label(printLabels, document.printStatus ?? "notRequired"),
    isRequired: document.isRequired ?? false,
    updatedAt: document.updatedAt ?? null,
    teacherComment: null,
    currentVersionNumber: document.currentVersionNumber ?? null,
    canAccept: document.status === "submitted",
    canReturn: document.status === "submitted",
  };
}

function toStageDocument(document: RawDocument): StageDocumentDto {
  return {
    id: document.id,
    name: document.name,
    typeCode: document.documentTypeId,
    typeName: document.name,
    electronicStatus: document.status,
    electronicStatusLabel: label(documentLabels, document.status),
    printStatus: document.printStatus ?? "notRequired",
    printStatusLabel: label(printLabels, document.printStatus ?? "notRequired"),
    isRequired: document.isRequired ?? false,
    updatedAt: document.updatedAt ?? null,
    teacherComment: null,
    canGenerate: false,
    canUpload: false,
    canSubmit: false,
  };
}

function toAssignment(raw: RawAssignment | null): AssignmentDto | null {
  if (!raw) return null;
  return {
    id: raw.id,
    title: raw.title,
    instructorContent: raw.instructorContent,
    requirements: raw.requirements,
    templateVersion: raw.templateVersion,
    assignedAt: raw.assignedAt,
    completedTasks: raw.completedTasks,
    acquiredSkills: raw.acquiredSkills,
    didacticUnits: raw.didacticUnits,
    reportUpdatedAt: raw.reportUpdatedAt,
    reportSubmittedAt: raw.reportSubmittedAt,
    canEditReport: false,
  };
}

function toVersion(version: RawDocumentVersion): DocumentVersion {
  return {
    id: version.id,
    versionNumber: version.versionNumber,
    source: version.source,
    sourceLabel: label(sourceLabels, version.source),
    fileName: version.fileName,
    sizeBytes: version.sizeBytes,
    createdAt: version.createdAt,
    teacherComment: version.teacherComment,
    downloadUrl: `/api/v1/documents/${version.documentId}/versions/${version.id}/download`,
  };
}

function toAssessment(raw: RawAssessment | null): AssessmentInfo | null {
  if (!raw) return null;
  return {
    grade: raw.grade,
    result: raw.result,
    resultLabel: label(resultLabels, raw.result),
    date: raw.assessedAt ? raw.assessedAt.slice(0, 10) : null,
    comment: raw.comment,
  };
}

function toTask(task: RawTask): TaskItem {
  return {
    id: task.id,
    title: task.title,
    description: task.description ?? "",
    deadline: task.deadline ?? "",
    status: task.status,
    statusLabel: label(taskLabels, task.status),
    teacherComment: task.teacherComment,
    isGroup: task.isGroup,
  };
}

/* ------------------------------------------------------------------ */
/* Teacher API                                                         */
/* ------------------------------------------------------------------ */

export const teacherApi = {
  async login(email: string, password: string): Promise<void> {
    await request<unknown>("/api/v1/auth/login", {
      method: "POST",
      body: JSON.stringify({ email, password }),
    });
  },

  async logout(): Promise<void> {
    await fetch("/api/v1/auth/logout", { method: "POST", credentials: "same-origin" });
    resetContext();
  },

  async me(): Promise<TeacherProfile> {
    const user = await request<RawUser>("/api/v1/auth/me");
    let teacher: RawTeacher | null = null;
    if (user.teacherId) {
      teacher = await request<RawTeacher>(`/api/v1/teachers/${user.teacherId}`).catch(() => null);
    }
    const fullName = teacher
      ? [teacher.lastName, teacher.firstName, teacher.middleName].filter(Boolean).join(" ")
      : user.displayName;
    return {
      id: user.id,
      fullName,
      shortName: fullName,
      position: teacher?.position ?? (user.role === "admin" ? "Учебная часть" : "Преподаватель"),
      teacherId: user.teacherId ?? "",
      specialtyCode: "",
      specialtyName: "",
      group: "",
    };
  },

  async dashboard(): Promise<TeacherDashboardResponse> {
    const context = await loadContext();
    const [awaitingReview, deadlines, practiceSummaries, overduePage] = await Promise.all([
      teacherApi.documents({ status: "submitted", pageSize: 5 }),
      request<RawDeadlines>("/api/v1/dashboard/upcoming-deadlines"),
      buildPracticeSummaries(context),
      request<Paged<RawTask>>("/api/v1/tasks?overdue=true&pageSize=10"),
    ]);

    const overdueStages: ProblemStageDto[] = overduePage.items.map((task) => {
      const ref = task.participantId ? context.participantById.get(task.participantId) : undefined;
      return {
        participantId: task.participantId ?? "",
        practiceName: ref?.practice.name ?? "Практика",
        stageId: task.id,
        stageName: task.title,
        reason: "Просрочено задание студента",
        plannedEnd: task.deadline,
      };
    });

    const upcomingDeadlines: DeadlineDto[] = [
      ...deadlines.tasks.map((task) => {
        const ref = context.participantById.get(task.participantId);
        return {
          date: task.deadline,
          title: task.title,
          daysLeft: daysLeft(task.deadline),
          participantId: task.participantId,
          practiceName: ref?.practice.name ?? "Практика",
          kind: "task",
        };
      }),
      ...deadlines.documents.map((document) => {
        const ref = context.participantById.get(document.participantId);
        return {
          date: document.dueDate,
          title: `Документ: ${document.name}`,
          daysLeft: daysLeft(document.dueDate),
          participantId: document.participantId,
          practiceName: ref ? `${ref.studentName} · ${ref.practice.name}` : "Практика",
          kind: "document",
        };
      }),
      ...deadlines.practices.map((practice) => ({
        date: practice.date,
        title: `Окончание практики: ${practice.name}`,
        daysLeft: daysLeft(practice.date),
        participantId: "",
        practiceName: practice.name,
        kind: "practice",
      })),
    ].sort((left, right) => left.date.localeCompare(right.date));

    return {
      practices: practiceSummaries,
      awaitingReview,
      overdueStages,
      upcomingDeadlines,
      notifications: await teacherApi.notifications(),
    };
  },

  async practices(): Promise<TeacherPracticesResponse> {
    const context = await loadContext();
    const items = await buildPracticeSummaries(context);
    items.sort((left, right) => {
      const rank = (status: string) => (status === "active" ? 0 : status === "planned" ? 1 : 2);
      return rank(left.status) - rank(right.status) || left.dateStart.localeCompare(right.dateStart);
    });
    return { items };
  },

  async practiceDetail(practiceId: string): Promise<RawPracticeDetail> {
    return request<RawPracticeDetail>(`/api/v1/practices/${practiceId}`);
  },

  async practiceRequirements(practiceId: string): Promise<RawStageRequirement[]> {
    return request<RawStageRequirement[]>(`/api/v1/practices/${practiceId}/document-requirements`);
  },

  async addPracticeRequirement(
    practiceId: string,
    stageId: string,
    input: { name: string; isRequired: boolean; order?: number },
  ): Promise<RawStageRequirement[]> {
    return request<RawStageRequirement[]>(
      `/api/v1/practices/${practiceId}/stages/${stageId}/document-requirements`,
      { method: "POST", body: JSON.stringify({ ...input, stageOrder: 1 }) },
    );
  },

  async removePracticeRequirement(practiceId: string, stageId: string, requirementId: string): Promise<RawStageRequirement[]> {
    return request<RawStageRequirement[]>(
      `/api/v1/practices/${practiceId}/stages/${stageId}/document-requirements/${requirementId}`,
      { method: "DELETE" },
    );
  },

  async uploadDocumentTemplate(
    file: File,
    metadata: { name: string; practiceTypeId?: string | null; professionalModule?: string | null; activate?: boolean },
  ): Promise<{ template: { id: string; name: string } }> {
    const form = new FormData();
    form.set("file", file);
    form.set("metadata", JSON.stringify({ ...metadata, documentTypeName: metadata.name, activate: metadata.activate ?? true }));
    return request<{ template: { id: string; name: string } }>("/api/v1/document-templates", {
      method: "POST",
      body: form,
    });
  },

  async practiceStudents(teacherPracticeId: string): Promise<TeacherStudentSummary[]> {
    const context = await loadContext();
    const participants = context.participantsByPractice.get(teacherPracticeId) ?? [];
    return Promise.all(
      participants.map(async (participant) => ({
        participantId: participant.id,
        studentName: participant.student?.fullName ?? "Студент",
        group: await groupName(participant.student?.groupId ?? null),
        organization: participant.organization?.name ?? "—",
        stage: participant.currentStageName ?? null,
        status: participant.status,
        statusLabel: participant.statusLabel || label(participantLabels, participant.status),
        progressPercent: participant.progressPercent,
        documents: {
          total: participant.documents.total,
          accepted: participant.documents.accepted,
          submitted: participant.documents.submitted,
          returned: participant.documents.returned,
          outstanding: participant.documents.notUploaded,
        },
      })),
    );
  },

  async studentPractice(participantId: string): Promise<InternshipDetailResponse> {
    const participant = await request<RawParticipantDetail>(`/api/v1/participants/${participantId}`);
    const practice = await request<RawPractice>(`/api/v1/practices/${participant.practiceId}`);
    const practiceDetail = await request<RawPracticeDetail>(`/api/v1/practices/${participant.practiceId}`).catch(
      () => null,
    );
    const teacher = practice.teacherId
      ? await request<RawTeacher>(`/api/v1/teachers/${practice.teacherId}`).catch(() => null)
      : null;
    const typeName = await practiceTypeName(practice.practiceTypeId);
    const [assignment, documentPage] = await Promise.all([
      request<RawAssignment | null>(`/api/v1/participants/${participantId}/assignment`).catch(() => null),
      request<Paged<RawDocument>>(`/api/v1/participants/${participantId}/documents?pageSize=100`).catch(
        () => ({ items: [], page: 1, pageSize: 100, total: 0 }) as Paged<RawDocument>,
      ),
    ]);
    const documents = documentPage.items;
    const documentsByStage = new Map<string, StageDocumentDto[]>();
    const otherDocuments: StageDocumentDto[] = [];
    for (const document of documents) {
      const mapped = toStageDocument(document);
      if (document.practiceStageId) {
        const list = documentsByStage.get(document.practiceStageId) ?? [];
        list.push(mapped);
        documentsByStage.set(document.practiceStageId, list);
      } else {
        otherDocuments.push(mapped);
      }
    }

    const stageMeta = new Map((practiceDetail?.stages ?? []).map((stage) => [stage.id, stage]));
    const perStageHours =
      practice.hours && (practiceDetail?.stages.length ?? 0) > 0
        ? Math.round(practice.hours / (practiceDetail?.stages.length ?? 1))
        : 0;

    const stages: InternshipStageDto[] = participant.stages.map((stage, index) => {
      const meta = stageMeta.get(stage.stageId);
      const plannedHours = meta?.plannedHours ?? perStageHours;
      return {
        id: stage.stageId,
        order: meta?.order ?? index + 1,
        course: practice.course ?? 0,
        semester: 0,
        name: stage.name,
        description: meta?.description ?? "",
        plannedStart: meta?.plannedStart ?? null,
        plannedEnd: meta?.plannedEnd ?? null,
        plannedHours,
        completedHours: stage.status === "completed" ? plannedHours : stage.status === "inProgress" ? Math.round(plannedHours / 2) : 0,
        status: stage.status,
        statusLabel: label(stageLabels, stage.status),
        isOverdue: false,
        hasProblems: false,
        documents: documentsByStage.get(stage.stageId) ?? [],
      } satisfies InternshipStageDto;
    });

    const currentStage =
      stages.find((stage) => stage.name === participant.currentStage?.name) ?? null;

    return {
      participantId: participant.id,
      practiceName: practice.name,
      practiceType: typeName,
      moduleId: null,
      moduleCode: moduleCodeOf(practice.professionalModule),
      moduleName: moduleNameOf(practice.professionalModule) || practice.name,
      specialtyCode: "",
      specialtyName: "",
      dateStart: practice.startDate,
      dateEnd: practice.endDate,
      organization: {
        name: participant.organization?.name ?? "—",
        address: "",
        phone: "",
        email: "",
        inn: "",
        contactPerson: participant.externalSupervisor.fullName ?? "",
      },
      collegeSupervisor: {
        fullName: teacher ? [teacher.lastName, teacher.firstName, teacher.middleName].filter(Boolean).join(" ") : "—",
        position: teacher?.position ?? "Преподаватель",
        phone: teacher?.phone ?? "",
      },
      organizationSupervisor: {
        fullName: participant.externalSupervisor.fullName ?? "—",
        position: participant.externalSupervisor.position ?? "",
        phone: participant.externalSupervisor.phone ?? "",
      },
      status: participant.status,
      statusLabel: participant.statusLabel,
      progressPercent: participant.progressPercent,
      stagesTotal: stages.length,
      stagesCompleted: stages.filter((stage) => stage.status === "completed").length,
      stagesInProgress: stages.filter((stage) => stage.status === "inProgress").length,
      stagesProblem: 0,
      plannedHours: practice.hours ?? sum(stages.map((stage) => stage.plannedHours)),
      completedHours: sum(stages.map((stage) => stage.completedHours)),
      documentsTotal: participant.documents.total,
      documentsAccepted: participant.documents.accepted,
      documentsOutstanding: participant.documents.notUploaded,
      currentStage,
      stages,
      otherDocuments,
      assignment: toAssignment(assignment),
      assessment: toAssessment(participant.assessment),
    };
  },

  async tasks(participantId: string): Promise<TaskItem[]> {
    const page = await request<Paged<RawTask>>(
      `/api/v1/tasks?participantId=${encodeURIComponent(participantId)}&pageSize=100`,
    );
    return page.items.map(toTask);
  },

  async documents(params?: {
    status?: string;
    participantId?: string;
    practiceId?: string;
    search?: string;
    pageSize?: number;
  }): Promise<TeacherDocumentItem[]> {
    const context = await loadContext();
    const query = new URLSearchParams({ pageSize: String(params?.pageSize ?? 100) });
    if (params?.status) query.set("status", params.status);
    if (params?.participantId) query.set("participantId", params.participantId);
    if (params?.practiceId) query.set("practiceId", params.practiceId);
    if (params?.search) query.set("search", params.search);
    const page = await request<Paged<RawDocument>>(`/api/v1/documents?${query.toString()}`);
    return page.items.map((document) => toDocumentItem(document, context));
  },

  async document(documentId: string): Promise<TeacherDocumentDetail> {
    const detail = await request<RawDocumentDetail>(`/api/v1/documents/${documentId}`);
    const context = await loadContext();
    const document = detail.document;
    const ref = context.participantById.get(document.participantId);

    const participant = await request<RawParticipantDetail>(`/api/v1/participants/${document.participantId}`).catch(
      () => null,
    );
    const practice = participant
      ? await request<RawPractice>(`/api/v1/practices/${participant.practiceId}`).catch(() => null)
      : null;

    const versions = detail.versions ?? [];
    const latest = versions[versions.length - 1] ?? null;
    const versionNumberById = new Map(versions.map((version) => [version.id, version.versionNumber]));

    const comments: TeacherCommentDto[] = (detail.reviews ?? []).map((review) => ({
      id: review.id,
      documentId: review.documentId,
      versionNumber: versionNumberById.get(review.documentVersionId) ?? null,
      authorName: "Преподаватель",
      authorRole: "Преподаватель",
      kind: review.decision === "accept" ? "acceptance" : "return",
      summary: review.comment ?? (review.decision === "accept" ? "Документ принят." : "Документ возвращён."),
      fullText: review.comment ?? (review.decision === "accept" ? "Документ принят." : "Документ возвращён."),
      createdAt: review.createdAt,
    }));

    return {
      documentId: document.id,
      participantId: document.participantId,
      studentName: participant?.student?.fullName ?? ref?.studentName ?? "Студент",
      practiceName: practice?.name ?? ref?.practice.name ?? "Практика",
      moduleCode: moduleCodeOf(practice?.professionalModule ?? null),
      stageName: participant?.currentStage?.name ?? null,
      typeCode: document.documentTypeId,
      typeName: document.name,
      status: document.status,
      statusLabel: label(documentLabels, document.status),
      content: document.content,
      updatedAt: document.updatedAt ?? null,
      teacherComment: detail.reviews?.at(-1)?.comment ?? null,
      versions: versions.map(toVersion),
      canAccept: document.status === "submitted",
      canReturn: document.status === "submitted",
      canComment: true,
      previewUrl: latest ? `/api/v1/documents/${document.id}/versions/${latest.id}/download` : null,
      downloadUrl: latest ? `/api/v1/documents/${document.id}/versions/${latest.id}/download` : null,
      comments,
      printStatus: document.printStatus ?? "notRequired",
      printStatusLabel: label(printLabels, document.printStatus ?? "notRequired"),
      isRequired: document.isRequired ?? false,
    };
  },

  async addComment(
    documentId: string,
    input: { kind: TeacherCommentDto["kind"]; summary: string; fullText?: string; versionNumber?: number },
  ): Promise<TeacherCommentDto> {
    return request<TeacherCommentDto>(`/api/v1/documents/${documentId}/comments`, {
      method: "POST",
      body: JSON.stringify(input),
    });
  },

  async acceptDocument(documentId: string, comment?: string | null): Promise<{ ok: boolean }> {
    await request<unknown>(`/api/v1/documents/${documentId}/review`, {
      method: "POST",
      body: JSON.stringify({ decision: "accept", comment: comment ?? undefined }),
    });
    resetContext();
    return { ok: true };
  },

  async returnDocument(documentId: string, comment?: string | null): Promise<{ ok: boolean }> {
    await request<unknown>(`/api/v1/documents/${documentId}/review`, {
      method: "POST",
      body: JSON.stringify({ decision: "return", comment: comment ?? "" }),
    });
    resetContext();
    return { ok: true };
  },

  /**
   * Reviews and other status changes use separate HTTP contracts.
   */
  async setTaskStatus(taskId: string, status: string): Promise<{ ok: boolean }> {
    if (status === "accepted" || status === "returned") {
      await request<unknown>(`/api/v1/tasks/${taskId}/review`, {
        method: "POST",
        body: JSON.stringify({
          decision: status === "accepted" ? "accept" : "return",
          comment: status === "accepted" ? undefined : "Возвращено преподавателем.",
        }),
      });
    } else {
      await request<unknown>(`/api/v1/tasks/${taskId}/status`, {
        method: "PATCH",
        body: JSON.stringify({ status }),
      });
    }
    resetContext();
    return { ok: true };
  },

  async commentTask(taskId: string, summary: string): Promise<{ ok: boolean }> {
    await request<unknown>(`/api/v1/tasks/${taskId}`, {
      method: "PATCH",
      body: JSON.stringify({ teacherComment: summary }),
    });
    resetContext();
    return { ok: true };
  },

  async saveAssessment(
    participantId: string,
    input: { grade: string | null; result: string; date: string; comment: string | null },
  ): Promise<AssessmentInfo> {
    const result = input.result === "failed" ? "failed" : "passed";
    const assessment = await request<RawAssessment>(`/api/v1/participants/${participantId}/assessment`, {
      method: "PUT",
      body: JSON.stringify({
        grade: input.grade,
        result,
        comment: input.comment ?? undefined,
        assessedAt: input.date || undefined,
      }),
    });
    resetContext();
    return toAssessment(assessment) as AssessmentInfo;
  },

  async notifications(): Promise<TeacherNotificationItem[]> {
    return request<TeacherNotificationItem[]>("/api/v1/notifications");
  },

  async markNotificationRead(id: string): Promise<{ ok: boolean }> {
    return request<{ ok: boolean }>(`/api/v1/notifications/${id}/read`, { method: "POST" });
  },

  async markAllNotificationsRead(): Promise<{ ok: boolean }> {
    return request<{ ok: boolean }>("/api/v1/notifications/read-all", { method: "POST" });
  },

  async assignments(): Promise<TeacherAssignmentItem[]> {
    const context = await loadContext();
    const page = await request<Paged<RawTask>>("/api/v1/tasks?pageSize=100");
    return page.items.map((task) => {
      const ref = task.participantId ? context.participantById.get(task.participantId) : undefined;
      const practice =
        ref?.practice ?? (task.practiceId ? context.practiceById.get(task.practiceId) : undefined) ?? null;
      return {
        participantId: task.participantId ?? "",
        practiceName: practice?.name ?? "Практика",
        moduleCode: moduleCodeOf(practice?.professionalModule ?? null),
        organization: ref?.organizationName ?? "—",
        dateStart: practice?.startDate ?? "",
        dateEnd: practice?.endDate ?? "",
        assignmentId: task.id,
        title: task.title,
        templateVersion: 0,
        assignedAt: task.createdAt,
        status: task.status,
        statusLabel: label(taskLabels, task.status),
        hasReport: task.status === "submitted" || task.status === "accepted" || task.status === "returned",
        reportUpdatedAt: null,
        reportSubmittedAt: task.reviewedAt,
        canChangeStatus: true,
        canComment: true,
      } satisfies TeacherAssignmentItem;
    });
  },

  async createAssignment(input: TeacherAssignmentInput): Promise<void> {
    if (!input.participantId) {
      throw new ApiRequestError(422, "Для создания задания выберите студента.");
    }
    await request<unknown>("/api/v1/tasks", {
      method: "POST",
      body: JSON.stringify({
        participantId: input.participantId,
        title: input.title,
        description: input.description || undefined,
        deadline: input.deadline || undefined,
      }),
    });
    resetContext();
  },

  async createPracticeAssignment(input: {
    practiceId: string;
    title: string;
    description?: string;
    deadline?: string;
  }): Promise<void> {
    await request<unknown>("/api/v1/tasks/group", {
      method: "POST",
      body: JSON.stringify({
        practiceId: input.practiceId,
        title: input.title,
        description: input.description || undefined,
        deadline: input.deadline || undefined,
      }),
    });
    resetContext();
  },

  async setParticipantStage(participantId: string, stageId: string, status: string): Promise<{ ok: boolean }> {
    await request<unknown>(`/api/v1/participants/${participantId}/stages/${stageId}`, {
      method: "PATCH",
      body: JSON.stringify({ status }),
    });
    resetContext();
    return { ok: true };
  },

  async completeStage(participantId: string, stageId: string): Promise<{ ok: boolean }> {
    return teacherApi.setParticipantStage(participantId, stageId, "completed");
  },

  async upcomingDeadlines(): Promise<DeadlineDto[]> {
    const data = await request<RawDeadlines>("/api/v1/dashboard/upcoming-deadlines");
    return [
      ...data.tasks.map((task) => ({
        date: task.deadline,
        title: task.title,
        daysLeft: daysLeft(task.deadline),
        participantId: task.participantId,
        practiceName: "Практика",
        kind: "task",
      })),
      ...data.documents.map((document) => ({
        date: document.dueDate,
        title: `Документ: ${document.name}`,
        daysLeft: daysLeft(document.dueDate),
        participantId: document.participantId,
        practiceName: "Практика",
        kind: "document",
      })),
      ...data.practices.map((practice) => ({
        date: practice.date,
        title: `Окончание практики: ${practice.name}`,
        daysLeft: daysLeft(practice.date),
        participantId: "",
        practiceName: practice.name,
        kind: "practice",
      })),
    ].sort((left, right) => left.date.localeCompare(right.date));
  },
};

export type { RawParticipantDetail as TeacherParticipantDetail, RawTask as TeacherRawTask };
export type TeacherStageRequirement = RawStageRequirement;
export type TeacherPracticeDetail = RawPracticeDetail;
export type TeacherPracticeStage = RawStage;

export const teacherQueryKeys = {
  me: ["teacher", "me"] as const,
  dashboard: ["teacher", "dashboard"] as const,
  practices: ["teacher", "practices"] as const,
  practiceDetail: (teacherPracticeId: string) =>
    ["teacher", "practices", teacherPracticeId, "detail"] as const,
  practiceRequirements: (teacherPracticeId: string) =>
    ["teacher", "practices", teacherPracticeId, "requirements"] as const,
  practiceStudents: (teacherPracticeId: string) =>
    ["teacher", "practices", teacherPracticeId, "students"] as const,
  studentPractice: (participantId: string) => ["teacher", "students", participantId] as const,
  tasks: (participantId: string) => ["teacher", "tasks", participantId] as const,
  documents: ["teacher", "documents"] as const,
  document: (documentId: string) => ["teacher", "documents", documentId] as const,
  notifications: ["teacher", "notifications"] as const,
  assignments: ["teacher", "assignments"] as const,
};

export function errorMessage(error: unknown): string {
  if (error instanceof ApiRequestError) return error.message;
  if (error instanceof Error) return error.message;
  return "Произошла непредвиденная ошибка.";
}
