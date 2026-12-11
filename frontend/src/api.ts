import type {
  ActionItem, ActionUpdate, GeneralUpdate, ActionItemSave, GeneralActionSave, ActionStatus, Dashboard, ImportResult, Invoice, InvoiceStatus, InvoiceUpdate,
  Meta, Named, Note, Person, ProjectDetail, ProjectListItem, ProjectSave, RecurringAction, TrackerRow,
} from './types';

type Params = Record<string, string | number | boolean | null | undefined>;

export function qs(params: Params = {}): string {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== null && v !== '') p.set(k, String(v));
  }
  const s = p.toString();
  return s ? `?${s}` : '';
}

async function request<T>(method: string, url: string, body?: unknown): Promise<T> {
  const isForm = body instanceof FormData;
  const res = await fetch(url, {
    method,
    headers: body && !isForm ? { 'Content-Type': 'application/json' } : undefined,
    body: body === undefined ? undefined : isForm ? body : JSON.stringify(body),
  });
  if (!res.ok) {
    let message = `Request failed (${res.status})`;
    try {
      const data = await res.json();
      if (data?.message) message = data.message;
      else if (data?.title) message = data.title + (data.errors ? ': ' + Object.values(data.errors).flat().join(' ') : '');
    } catch { /* not JSON */ }
    throw new Error(message);
  }
  if (res.status === 204) return undefined as T;
  return res.json() as Promise<T>;
}

const get = <T,>(url: string) => request<T>('GET', url);
const post = <T,>(url: string, body?: unknown) => request<T>('POST', url, body ?? {});
const put = <T,>(url: string, body: unknown) => request<T>('PUT', url, body);
const patch = <T,>(url: string, body: unknown) => request<T>('PATCH', url, body);
const del = (url: string) => request<void>('DELETE', url);

const actionBase = (general: boolean) => (general ? '/api/general-actions' : '/api/action-items');

export const api = {
  meta: () => get<Meta>('/api/meta'),

  people: (params: Params = {}) => get<Person[]>('/api/people' + qs(params)),
  createPerson: (b: Omit<Person, 'personId'>) => post<Person>('/api/people', b),
  updatePerson: (id: number, b: Omit<Person, 'personId'>) => put<Person>(`/api/people/${id}`, b),
  deletePerson: (id: number) => del(`/api/people/${id}`),

  clients: (params: Params = {}) => get<Named[]>('/api/clients' + qs(params)),
  createClient: (b: { name: string; isActive: boolean }) => post<Named>('/api/clients', b),
  updateClient: (id: number, b: { name: string; isActive: boolean }) => put<Named>(`/api/clients/${id}`, b),
  deleteClient: (id: number) => del(`/api/clients/${id}`),

  serviceAreas: (params: Params = {}) => get<Named[]>('/api/service-areas' + qs(params)),
  createServiceArea: (b: { name: string; isActive: boolean }) => post<Named>('/api/service-areas', b),
  updateServiceArea: (id: number, b: { name: string; isActive: boolean }) => put<Named>(`/api/service-areas/${id}`, b),
  deleteServiceArea: (id: number) => del(`/api/service-areas/${id}`),

  projects: (params: Params = {}) => get<ProjectListItem[]>('/api/projects' + qs(params)),
  project: (id: number) => get<ProjectDetail>(`/api/projects/${id}`),
  createProject: (b: ProjectSave) => post<ProjectListItem>('/api/projects', b),
  updateProject: (id: number, b: ProjectSave) => put<ProjectListItem>(`/api/projects/${id}`, b),
  closeProject: (id: number, b: { closedDate: string | null; reason: string | null; cancelOpenItems: boolean }) =>
    post<ProjectListItem>(`/api/projects/${id}/close`, b),
  reopenProject: (id: number) => post<ProjectListItem>(`/api/projects/${id}/reopen`),
  deleteProject: (id: number) => del(`/api/projects/${id}`),
  missingInvoiceActions: () => get<{ count: number }>('/api/projects/invoice-actions/missing'),
  createInvoiceActions: () => post<{ created: number }>('/api/projects/invoice-actions'),

  addNote: (projectId: number, b: { noteDate: string | null; noteText: string }) => post<Note>(`/api/projects/${projectId}/notes`, b),
  deleteNote: (noteId: number) => del(`/api/projects/notes/${noteId}`),

  generalUpdates: (projectId: number) => get<GeneralUpdate[]>(`/api/projects/${projectId}/general-updates`),
  addGeneralUpdate: (projectId: number, updateText: string) => post<GeneralUpdate>(`/api/projects/${projectId}/general-updates`, { updateText }),

  tracker: (params: Params) => get<TrackerRow[]>('/api/tracker' + qs(params)),
  updateInvoice: (id: number, b: InvoiceUpdate) => put<Invoice>(`/api/invoices/${id}`, b),
  bulkInvoices: (ids: number[], status: InvoiceStatus, invoiceDate: string | null) =>
    post<{ updated: number }>('/api/invoices/bulk', { invoiceTrackingIds: ids, status, invoiceDate }),

  actionItems: (params: Params = {}) => get<ActionItem[]>('/api/action-items' + qs(params)),
  createAction: (b: ActionItemSave) => post<ActionItem>('/api/action-items', b),
  updateAction: (id: number, b: ActionItemSave) => put<ActionItem>(`/api/action-items/${id}`, b),
  createGeneralAction: (b: GeneralActionSave) => post<ActionItem>('/api/general-actions', b),
  updateGeneralAction: (id: number, b: GeneralActionSave) => put<ActionItem>(`/api/general-actions/${id}`, b),
  // The functions below take the item's `isGeneral` flag because General items live in their own table.
  setActionStatus: (id: number, status: ActionStatus, general = false) =>
    patch<ActionItem>(`${actionBase(general)}/${id}/status`, { status }),
  deleteAction: (id: number, general = false) => del(`${actionBase(general)}/${id}`),
  actionUpdates: (id: number, general = false) => get<ActionUpdate[]>(`${actionBase(general)}/${id}/updates`),
  addActionUpdate: (id: number, b: { updateDate: string | null; updateText: string }, general = false) =>
    post<ActionItem>(`${actionBase(general)}/${id}/updates`, b),
  deleteActionUpdate: (updateId: number, general = false) => del(`${actionBase(general)}/updates/${updateId}`),

  recurring: (projectId: number) => get<RecurringAction[]>('/api/recurring-actions' + qs({ projectId })),
  createRecurring: (b: Omit<RecurringAction, 'recurringActionId'>) => post<RecurringAction>('/api/recurring-actions', b),
  updateRecurring: (id: number, b: Omit<RecurringAction, 'recurringActionId'>) => put<RecurringAction>(`/api/recurring-actions/${id}`, b),
  deleteRecurring: (id: number) => del(`/api/recurring-actions/${id}`),

  dashboard: (params: Params) => get<Dashboard>('/api/dashboard' + qs(params)),

  importExcel: (file: File) => {
    const fd = new FormData();
    fd.append('file', file);
    return request<ImportResult>('POST', '/api/excel/import', fd);
  },
};

/** Download links are plain GETs - the browser saves the file. */
export const downloads = {
  tracker: (params: Params) => '/api/excel/tracker' + qs(params),
  actionItems: (params: Params) => '/api/excel/action-items' + qs(params),
  template: () => '/api/excel/template',
};
