// Mirrors backend/FinTracker.Api/Dtos/Dtos.cs

export type Role = 'Partner' | 'Director' | 'Manager';
export type BillingType = 'Direct' | 'Central';
export type ProjectStatus = 'Active' | 'Closed';
export type InvoiceStatus = 'Pending' | 'ToBeRaised' | 'OnHold' | 'Raised' | 'NotRequired';
export type ActionStatus = 'Open' | 'InProgress' | 'Done' | 'Cancelled';
export type Priority = 'Low' | 'Normal' | 'High';

export interface Person { personId: number; fullName: string; email: string | null; role: Role; isActive: boolean; }
export interface Named { id: number; name: string; isActive: boolean; }

export interface Meta {
  currentMonth: string;
  invoiceStatuses: { value: InvoiceStatus; label: string }[];
}

export interface ProjectListItem {
  projectId: number;
  wbsL2: string;
  wbsDescription: string | null;
  clientId: number; clientName: string;
  partnerId: number; partnerName: string;
  directorId: number | null; directorName: string | null;
  managerId: number; managerName: string;
  serviceAreaId: number | null; serviceArea: string | null;
  billingType: BillingType;
  status: ProjectStatus;
  startDate: string | null;
  closedDate: string | null;
  openActionItems: number;
  currentMonthInvoiceStatus: InvoiceStatus | null;
  nsr: number | null;
  wip: number | null;
}

export interface ProjectSave {
  wbsL2: string;
  wbsDescription: string | null;
  clientId: number;
  partnerId: number;
  directorId: number | null;
  managerId: number;
  serviceAreaId: number | null;
  billingType: BillingType;
  startDate: string | null;
}

export interface Invoice {
  invoiceTrackingId: number;
  projectId: number;
  periodMonth: string;
  status: InvoiceStatus;
  invoiceNumber: string | null;
  invoiceAmount: number | null;
  invoiceDate: string | null;
  remarks: string | null;
  updatedAt: string;
}

export interface InvoiceUpdate {
  status: InvoiceStatus;
  invoiceNumber: string | null;
  invoiceAmount: number | null;
  invoiceDate: string | null;
  remarks: string | null;
}

export interface TrackerRow {
  projectId: number;
  wbsL2: string;
  wbsDescription: string | null;
  clientName: string;
  partnerName: string;
  directorName: string | null;
  managerName: string;
  serviceArea: string | null;
  billingType: BillingType;
  invoice: Invoice | null;
  openActionItems: number;
  latestNote: string | null;
  latestNoteDate: string | null;
}

export interface ActionItem {
  actionItemId: number;
  projectId: number;
  wbsL2: string;
  clientName: string;
  managerId: number;
  managerName: string;
  partnerName: string;
  billingType: BillingType;
  title: string;
  description: string | null;
  source: 'Manual' | 'Invoice' | 'Recurring' | 'General';
  status: ActionStatus;
  priority: Priority;
  dueDate: string | null;
  periodMonth: string | null;
  completedDate: string | null;
  isOverdue: boolean;
  updatedAt: string;
  latestUpdate: string | null;
  latestUpdateDate: string | null;
  updateCount: number;
  /** True for the General bucket: no project, managerId/managerName are the person it is allocated to. */
  isGeneral: boolean;
}

export interface ActionUpdate { updateId: number; actionItemId: number; updateDate: string; updateText: string; createdAt: string; }

export interface ActionItemSave {
  projectId: number;
  title: string;
  description: string | null;
  status: ActionStatus | null;
  priority: Priority | null;
  dueDate: string | null;
}

export interface GeneralActionSave {
  personId: number;
  title: string;
  description: string | null;
  status: ActionStatus | null;
  priority: Priority | null;
  dueDate: string | null;
}

export interface RecurringAction {
  recurringActionId: number;
  projectId: number;
  title: string;
  description: string | null;
  frequency: 'Monthly' | 'Quarterly';
  dueDay: number;
  startMonth: string;
  endMonth: string | null;
  isActive: boolean;
}

export interface GeneralUpdate { generalUpdateId: number; projectId: number; updateText: string; createdAt: string; }

export interface Note { noteId: number; projectId: number; noteDate: string; noteText: string; createdAt: string; }

export interface ProjectDetail {
  project: ProjectListItem;
  closureReason: string | null;
  invoices: Invoice[];
  actionItems: ActionItem[];
  recurringActions: RecurringAction[];
  notes: Note[];
}

export interface ManagerSummary {
  managerId: number;
  managerName: string;
  email: string | null;
  activeProjects: number;
  outstandingInvoices: number;
  openActionItems: number;
  overdueActionItems: number;
}

export interface Dashboard {
  month: string;
  activeProjects: number;
  directProjects: number;
  centralProjects: number;
  invoicesRaised: number;
  invoicesOutstanding: number;
  invoicesNotRequired: number;
  raisedAmount: number;
  openActionItems: number;
  overdueActionItems: number;
  managers: ManagerSummary[];
  overdueItems: ActionItem[];
  outstandingInvoices: TrackerRow[];
}

export interface ImportResult {
  rowsRead: number;
  projectsCreated: number;
  projectsUpdated: number;
  notesAdded: number;
  actionItemsAdded: number;
  errors: string[];
}
