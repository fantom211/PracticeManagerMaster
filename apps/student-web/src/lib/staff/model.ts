export type Value =
  | string
  | number
  | boolean
  | null
  | Value[]
  | { [key: string]: Value };
export type Row = { id: string; [key: string]: Value };
export type Role = "admin" | "teacher";
export type StaffUser = {
  id: string;
  email: string;
  displayName: string;
  role: Role;
  teacherId: string | null;
};
export type PageResult = {
  items: Row[];
  page: number;
  pageSize: number;
  total: number;
};
export type Field = {
  key: string;
  label: string;
  type?:
    | "text"
    | "textarea"
    | "number"
    | "date"
    | "email"
    | "password"
    | "checkbox"
    | "multiselect"
    | "select";
  required?: boolean;
  reference?: string;
  options?: string[];
};
export type Resource = {
  title: string;
  singular: string;
  columns: string[];
  fields: Field[];
  admin?: boolean;
  readonly?: boolean;
};

export const statusLabels: Record<string, string> = {
  draft: "Черновик",
  planned: "Запланирована",
  active: "Текущая",
  completed: "Завершена",
  cancelled: "Отменена",
  assigned: "Назначено",
  notStarted: "Не начато",
  inProgress: "В процессе",
  submitted: "На проверке",
  accepted: "Принято",
  returned: "Возвращено",
  notUploaded: "Не загружено",
  passed: "Зачтено",
  failed: "Не зачтено",
  notAssessed: "Не оценено",
  onApproval: "На согласовании",
  expired: "Истёк",
  terminated: "Расторгнут",
  archived: "В архиве",
  required: "Требуется",
  notSubmitted: "Не сдано",
  admin: "Учебная часть",
  teacher: "Преподаватель",
};
const name: Field = { key: "name", label: "Название", required: true };
const contact: Field[] = [
  { key: "phone", label: "Телефон" },
  { key: "email", label: "Email", type: "email" },
];
const person: Field[] = [
  { key: "lastName", label: "Фамилия", required: true },
  { key: "firstName", label: "Имя", required: true },
  { key: "middleName", label: "Отчество" },
];
const reference = (
  key: string,
  label: string,
  resource: string,
  required = true,
): Field => ({ key, label, reference: resource, type: "select", required });
export const resources: Record<string, Resource> = {
  practices: {
    title: "Практики",
    singular: "Практика",
    columns: ["code", "name", "groupId", "teacherId", "status"],
    fields: [
      name,
      reference(
        "professionalModuleId",
        "Профессиональный модуль",
        "professional-modules",
      ),
      reference("practiceTypeId", "Вид практики", "practice-types"),
      {
        key: "groupIds",
        label: "Группы",
        reference: "groups",
        type: "multiselect",
      },
      reference("teacherId", "Руководитель практики", "teachers"),
      {
        key: "curriculumPracticeId",
        label: "Строка учебного плана",
        reference: "curriculum-practices",
        type: "select",
        required: false,
      },      { key: "course", label: "Курс", type: "number" },
      { key: "hours", label: "Часы", type: "number" },
      { key: "startDate", label: "Начало", type: "date" },
      { key: "endDate", label: "Окончание", type: "date" },
    ],
  },
  students: {
    title: "Студенты",
    singular: "Студент",
    admin: true,
    columns: ["fullName", "groupId", "studentNumber", "email"],
    fields: [
      ...person,
      reference("groupId", "Группа", "groups"),
      {
        key: "studentNumber",
        label: "Номер студенческого билета",
        required: true,
      },
      { key: "fullNameDative", label: "ФИО в дательном падеже" },
      { key: "fullNameGenitive", label: "ФИО в родительном падеже" },
      ...contact,
    ],
  },
  groups: {
    title: "Группы",
    singular: "Группа",
    admin: true,
    columns: ["name", "specialtyId", "admissionYear", "graduationYear"],
    fields: [
      name,
      reference("specialtyId", "Специальность", "specialties"),
      {
        key: "admissionYear",
        label: "Год поступления",
        type: "number",
        required: true,
      },
      {
        key: "graduationYear",
        label: "Год выпуска",
        type: "number",
        required: true,
      },
    ],
  },
  teachers: {
    title: "Преподаватели",
    singular: "Преподаватель",
    admin: true,
    columns: ["fullName", "position", "phone", "email"],
    fields: [
      ...person,
      { key: "position", label: "Должность" },
      ...contact,
      { key: "telegram", label: "Telegram" },
      { key: "whatsapp", label: "WhatsApp" },
      { key: "vk", label: "ВКонтакте" },
    ],
  },
  specialties: {
    title: "Специальности",
    singular: "Специальность",
    admin: true,
    columns: ["code", "name", "qualification"],
    fields: [
      { key: "code", label: "Код", required: true },
      name,
      { key: "qualification", label: "Квалификация" },
    ],
  },
  organizations: {
    title: "Организации",
    singular: "Организация",
    columns: ["name", "inn", "actualAddress", "contactPerson", "phone"],
    fields: [
      name,
      { key: "fullName", label: "Полное наименование" },
      { key: "shortName", label: "Краткое наименование" },
      { key: "legalForm", label: "Организационно-правовая форма" },
      { key: "legalFormGenitive", label: "Правовая форма (род. падеж)" },
      { key: "inn", label: "ИНН" },
      { key: "kpp", label: "КПП" },
      { key: "ogrn", label: "ОГРН" },
      { key: "ogrnip", label: "ОГРНИП" },
      { key: "okpo", label: "ОКПО" },
      { key: "okved", label: "ОКВЭД" },
      { key: "website", label: "Сайт" },
      { key: "legalAddress", label: "Юридический адрес", type: "textarea" },
      { key: "actualAddress", label: "Фактический адрес", type: "textarea" },
      { key: "postalAddress", label: "Почтовый адрес", type: "textarea" },
      { key: "contactPerson", label: "Контактное лицо" },
      { key: "contactPersonPosition", label: "Должность контактного лица" },
      { key: "contactPersonPhone", label: "Телефон контактного лица" },
      { key: "directorFullName", label: "ФИО руководителя" },
      { key: "directorShortName", label: "Краткое ФИО руководителя" },
      { key: "directorPosition", label: "Должность руководителя" },
      {
        key: "directorPositionGenitive",
        label: "Должность руководителя (род. падеж)",
      },
      { key: "directorNameGenitive", label: "ФИО руководителя (род. падеж)" },
      { key: "directorAuthority", label: "Основание полномочий" },
      { key: "directorActingForm", label: "Форма исполнения обязанностей" },
      {
        key: "practiceSupervisorFullName",
        label: "Руководитель практики от организации",
      },
      {
        key: "practiceSupervisorPosition",
        label: "Должность руководителя практики",
      },
      {
        key: "practiceSupervisorPhone",
        label: "Телефон руководителя практики",
      },
      {
        key: "practiceSupervisorEmail",
        label: "Email руководителя практики",
        type: "email",
      },
      ...contact,
    ],
  },
  "curriculum-plans": {
    title: "Учебные планы",
    singular: "Учебный план",
    admin: true,
    columns: ["academicYear", "specialtyId", "admissionYear", "status"],
    fields: [
      { key: "academicYear", label: "Учебный год", required: true },
      reference("specialtyId", "Специальность", "specialties"),
      {
        key: "admissionYear",
        label: "Год набора",
        type: "number",
        required: true,
      },
      { key: "notes", label: "Примечание", type: "textarea" },
    ],
  },
  "professional-modules": {
    title: "Профессиональные модули",
    singular: "Профессиональный модуль",
    admin: true,
    columns: ["code", "name", "specialtyId"],
    fields: [
      { key: "code", label: "Код ПМ", required: true },
      name,
      reference("specialtyId", "Специальность", "specialties"),
    ],
  },
  "practice-types": {
    title: "Виды практик",
    singular: "Вид практики",
    admin: true,
    columns: ["name", "description"],
    fields: [name, { key: "description", label: "Описание", type: "textarea" }],
  },
  "document-types": {
    title: "Виды документов",
    singular: "Вид документа",
    admin: true,
    columns: ["code", "name", "description"],
    fields: [
      name,
      { key: "description", label: "Описание", type: "textarea" },
    ],
  },
  "practice-catalog": {
    title: "Каталог практик",
    singular: "Практика каталога",
    admin: true,
    columns: [
      "name",
      "professionalModuleId",
      "practiceTypeId",
      "semester",
      "hours",
    ],
    fields: [
      name,
      reference("specialtyId", "Специальность", "specialties"),
      reference(
        "professionalModuleId",
        "Профессиональный модуль",
        "professional-modules",
      ),
      reference("practiceTypeId", "Вид практики", "practice-types"),
      { key: "semester", label: "Семестр", type: "number", required: true },
      { key: "hours", label: "Часы", type: "number", required: true },
    ],
  },
  "document-requirements": {
    title: "Требования к документам",
    singular: "Требование к документу",
    admin: true,
    columns: ["practiceTypeId", "documentTypeId", "isRequired", "stageOrder"],
    fields: [
      reference("practiceTypeId", "Вид практики", "practice-types"),
      reference("documentTypeId", "Вид документа", "document-types"),
      { key: "isRequired", label: "Обязательный документ", type: "checkbox" },
      {
        key: "stageOrder",
        label: "Порядок этапа",
        type: "number",
        required: true,
      },
    ],
  },
  tasks: {
    title: "Задания",
    singular: "Задание",
    columns: ["title", "participantId", "deadline", "status"],
    fields: [
      { key: "title", label: "Задание", required: true },
      reference("participantId", "Студент на практике", "participants"),
      { key: "description", label: "Содержание", type: "textarea" },
      { key: "deadline", label: "Срок сдачи", type: "date", required: true },
    ],
  },
  documents: {
    title: "Документы",
    singular: "Документ",
    columns: ["name", "participantId", "status", "dueDate", "printStatus"],
    fields: [],
    readonly: true,
  },
  contracts: {
    title: "Договоры",
    singular: "Договор",
    admin: true,
    columns: ["number", "organizationId", "validFrom", "validTo", "status"],
    fields: [
      { key: "number", label: "Номер договора", required: true },
      reference("organizationId", "Организация", "organizations"),
      {
        key: "validFrom",
        label: "Начало действия",
        type: "date",
        required: true,
      },
      {
        key: "validTo",
        label: "Окончание действия",
        type: "date",
        required: true,
      },
      { key: "notes", label: "Примечание", type: "textarea" },
    ],
  },
  "document-templates": {
    title: "Шаблоны документов",
    singular: "Шаблон документа",
    admin: true,
    columns: ["name", "code", "version", "isActive"],
    fields: [
      name,
      { key: "code", label: "Код шаблона", required: true },
      reference("documentTypeId", "Вид документа", "document-types", false),
      reference("practiceTypeId", "Вид практики", "practice-types", false),
      { key: "professionalModule", label: "Профессиональный модуль" },
    ],
  },
  notifications: {
    title: "Уведомления",
    singular: "Уведомление",
    columns: ["title", "message", "createdAt", "isRead"],
    fields: [],
    readonly: true,
  },
  "audit-logs": {
    title: "Журнал действий",
    singular: "Действие",
    admin: true,
    columns: ["createdAt", "userEmail", "action", "entityType", "entityId"],
    fields: [],
    readonly: true,
  },
};

export const extraFields: Record<string, Field[]> = {
  stages: [
    { key: "order", label: "Номер этапа", type: "number", required: true },
    { key: "description", label: "Описание", type: "textarea" },
    {
      key: "plannedHours",
      label: "Плановые часы",
      type: "number",
      required: true,
    },
    { key: "plannedStart", label: "Начало", type: "date", required: true },
    { key: "plannedEnd", label: "Окончание", type: "date", required: true },
    reference("teacherId", "Преподаватель этапа", "teachers", false),
    {
      key: "groupIds",
      label: "Группы этапа",
      reference: "groups",
      type: "multiselect",
    },
    {
      key: "studentIds",
      label: "Отдельные студенты",
      reference: "students",
      type: "multiselect",
    },
  ],
  participants: [
    reference("studentId", "Студент", "students"),
    reference("organizationId", "Организация", "organizations", false),
    { key: "externalSupervisorName", label: "Руководитель от организации" },
    { key: "externalSupervisorPosition", label: "Должность руководителя" },
    { key: "externalSupervisorPhone", label: "Телефон руководителя" },
  ],
  "curriculum-practices": [
    name,
    reference(
      "professionalModuleId",
      "Профессиональный модуль",
      "professional-modules",
    ),
    reference("practiceTypeId", "Вид практики", "practice-types"),
    { key: "course", label: "Курс", type: "number", required: true },
    { key: "semester", label: "Семестр", type: "number", required: true },
    { key: "hours", label: "Часы", type: "number", required: true },
    { key: "plannedStart", label: "Начало", type: "date" },
    { key: "plannedEnd", label: "Окончание", type: "date" },
    { key: "sortOrder", label: "Порядок", type: "number", required: true },
  ],
  assessments: [
    {
      key: "grade",
      label: "Оценка",
      type: "select",
      options: ["5", "4", "3", "2", "Зачёт"],
    },
    {
      key: "result",
      label: "Результат",
      type: "select",
      options: ["notAssessed", "passed", "failed"],
      required: true,
    },
    { key: "assessedAt", label: "Дата", type: "date", required: true },
    { key: "comment", label: "Комментарий", type: "textarea" },
  ],
};
export const columnLabels: Record<string, string> = {
  name: "Название",
  title: "Название",
  lastName: "Фамилия",
  firstName: "Имя",
  middleName: "Отчество",
  groupId: "Группа",
  specialtyId: "Специальность",
  teacherId: "Руководитель",
  practiceId: "Практика",
  participantId: "Студент",
  studentId: "Студент",
  organizationId: "Организация",
  studentNumber: "Номер билета",
  status: "Статус",
  printStatus: "Печать",
  startDate: "Начало",
  endDate: "Окончание",
  validFrom: "Действует с",
  validTo: "Действует до",
  userEmail: "Сотрудник",
  entityType: "Объект",
  plannedStart: "Начало",
  plannedEnd: "Окончание",
  dueDate: "Срок сдачи",
  deadline: "Срок сдачи",
  academicYear: "Учебный год",
  admissionYear: "Год набора",
  graduationYear: "Год выпуска",
  email: "Email",
  phone: "Телефон",
  position: "Должность",
  qualification: "Квалификация",
  code: "Код",
  inn: "ИНН",
  actualAddress: "Адрес",
  contactPerson: "Контактное лицо",
  description: "Описание",
  number: "Номер",
  version: "Версия",
  isActive: "Активен",
  isRead: "Прочитано",
  createdAt: "Дата",
  actor: "Пользователь",
  action: "Действие",
  entity: "Раздел",
  entityId: "Объект",
  order: "Порядок",
  plannedHours: "План, ч.",
  completedHours: "Факт, ч.",
  workDescription: "Выполненные работы",
  date: "Дата",
  supervisorMark: "Отметка",
  hours: "Часы",
  semester: "Семестр",
  course: "Курс",
  professionalModuleId: "ПМ",
  practiceTypeId: "Вид практики",
  sortOrder: "Порядок",
  grade: "Оценка",
  result: "Результат",
  comment: "Комментарий",
  fileName: "Файл",
  versionNumber: "Версия",
  decision: "Решение",
  summary: "Комментарий",
  fullText: "Текст",
  kind: "Тип",
  isRequired: "Обязательный",
  documentTypeId: "Вид документа",
  stageOrder: "Этап",
  externalSupervisorName: "Руководитель от организации",
  notes: "Примечание",
  fullName: "ФИО",
  practiceName: "Практика",
  shortName: "Краткое наименование",
  legalForm: "Правовая форма",
  legalFormGenitive: "Правовая форма (род. п.)",
  kpp: "КПП",
  ogrnip: "ОГРНИП",
  okpo: "ОКПО",
  okved: "ОКВЭД",
  website: "Сайт",
  postalAddress: "Почтовый адрес",
  contactPersonPosition: "Должность контактного лица",
  contactPersonPhone: "Телефон контактного лица",
  directorShortName: "Краткое ФИО руководителя",
  directorPosition: "Должность руководителя",
  directorPositionGenitive: "Должность руководителя (род. п.)",
  directorNameGenitive: "ФИО руководителя (род. п.)",
  directorAuthority: "Основание полномочий",
  directorActingForm: "Форма исполнения обязанностей",
  practiceSupervisorFullName: "Руководитель практики",
  practiceSupervisorPosition: "Должность руководителя практики",
  practiceSupervisorPhone: "Телефон руководителя практики",
  practiceSupervisorEmail: "Email руководителя практики",
  telegram: "Telegram",
  whatsapp: "WhatsApp",
  vk: "ВКонтакте",
  collegeType: "Тип колледжа",
  groupName: "Группа",
  organizationName: "Организация",
  progressPercent: "Прогресс, %",
  studentName: "Студент",
};
export const displayName = (row: Row) =>
  String(
    row.name ??
      row.title ??
      row.number ??
      row.academicYear ??
      ([row.lastName, row.firstName, row.middleName]
        .filter(Boolean)
        .join(" ") ||
        row.id),
  );
export function text(value: Value | undefined): string {
  if (value === null || value === undefined || value === "") return "—";
  if (typeof value === "boolean") return value ? "Да" : "Нет";
  if (Array.isArray(value)) return value.map(text).join(", ");
  if (typeof value === "object")
    return text(value.name ?? value.title ?? value.fullName);
  if (typeof value === "string" && statusLabels[value])
    return statusLabels[value];
  if (typeof value === "string" && /^\d{4}-\d{2}-\d{2}/.test(value))
    return new Date(value).toLocaleDateString("ru-RU");
  return String(value);
}
export function contractNumber(date = new Date()): string {
  const day = String(date.getDate()).padStart(2, "0");
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const year = String(date.getFullYear()).slice(-2);
  return `${day}${month}${year}`;
}
export function documentReady(document: Row): boolean {
  const status = String(document.status ?? "");
  const printStatus = String(document.printStatus ?? "");
  return (
    ["submitted", "accepted"].includes(status) &&
    ["submitted", "accepted"].includes(printStatus)
  );
}
export const collegeTypes = [
  "Колледж",
  "Техникум",
  "Училище",
  "Институт",
  "Академия",
];
