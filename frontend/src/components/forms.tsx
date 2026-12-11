import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api } from '../api';
import { ACTION_STATUSES, INVOICE_STATUSES, actionLabel, fmtDate, invoiceLabel, monthLabel, todayIso } from '../format';
import type {
  ActionItem, ActionStatus, BillingType, Invoice, InvoiceStatus, Priority, ProjectListItem, RecurringAction, Role,
} from '../types';
import { ErrorBox, Field, Modal, useLookups, useToast } from './ui';
import { ProgressCell } from './Progress';

/** Refresh everything that depends on projects / invoices / actions. */
export function useInvalidateAll() {
  const qc = useQueryClient();
  return () => {
    for (const k of ['projects', 'project', 'tracker', 'action-items', 'dashboard', 'people', 'clients', 'service-areas'])
      qc.invalidateQueries({ queryKey: [k] });
  };
}

// =====================================================================
// Picker with "+ Add new…" option (creates the master record on save)
// =====================================================================
const NEW = '__new';
/** Project dropdown value for the General bucket (an action item that belongs to a person, not a project). */
const ALL = '__all';

function Picker({ label, value, onChange, options, newValue, onNewValue, optional, newLabel }: {
  label: string;
  /** Placeholder noun for the "+ Add new…" input, e.g. "person". Defaults to the label. */
  newLabel?: string;
  value: string;
  onChange: (v: string) => void;
  options: { id: number; name: string; isActive?: boolean }[];
  newValue: string;
  onNewValue: (v: string) => void;
  optional?: boolean;
}) {
  return (
    <Field label={label}>
      <select className="input" value={value} onChange={(e) => onChange(e.target.value)} required={!optional}>
        <option value="">{optional ? '— None —' : 'Select…'}</option>
        {options.filter((o) => o.isActive !== false || String(o.id) === value).map((o) => (
          <option key={o.id} value={o.id}>{o.name}</option>
        ))}
        <option value={NEW}>+ Add new…</option>
      </select>
      {value === NEW && (
        <input className="input mt-6" placeholder={`New ${(newLabel ?? label).toLowerCase()} name`} value={newValue}
          onChange={(e) => onNewValue(e.target.value)} required autoFocus />
      )}
    </Field>
  );
}

// =====================================================================
// Project add / edit
// =====================================================================
export function ProjectModal({ project, onClose, onSaved }: {
  project?: ProjectListItem;
  onClose: () => void;
  onSaved?: (p: ProjectListItem) => void;
}) {
  const lk = useLookups();
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const s = (n: number | null | undefined) => (n ? String(n) : '');

  const [f, setF] = useState({
    wbsL2: project?.wbsL2 ?? '',
    wbsDescription: project?.wbsDescription ?? '',
    clientId: s(project?.clientId),
    partnerId: s(project?.partnerId),
    directorId: s(project?.directorId),
    managerId: s(project?.managerId),
    serviceAreaId: s(project?.serviceAreaId),
    billingType: (project?.billingType ?? 'Direct') as BillingType,
    startDate: project?.startDate ?? '',
  });
  const [newNames, setNewNames] = useState<Record<string, string>>({});
  const set = (k: keyof typeof f) => (v: string) => setF((x) => ({ ...x, [k]: v }));
  const setNew = (k: string) => (v: string) => setNewNames((x) => ({ ...x, [k]: v }));

  const save = useMutation({
    mutationFn: async () => {
      // create any "+ Add new…" entries first
      const resolvePerson = async (key: 'partnerId' | 'directorId' | 'managerId', role: Role) =>
        f[key] === NEW ? (await api.createPerson({ fullName: newNames[key], email: null, role, isActive: true })).personId
          : f[key] ? Number(f[key]) : null;

      const clientId = f.clientId === NEW ? (await api.createClient({ name: newNames.clientId, isActive: true })).id : Number(f.clientId);
      const serviceAreaId = f.serviceAreaId === NEW
        ? (await api.createServiceArea({ name: newNames.serviceAreaId, isActive: true })).id
        : f.serviceAreaId ? Number(f.serviceAreaId) : null;

      const body = {
        wbsL2: f.wbsL2.trim(),
        wbsDescription: f.wbsDescription.trim() || null,
        clientId,
        partnerId: (await resolvePerson('partnerId', 'Partner'))!,
        directorId: await resolvePerson('directorId', 'Director'),
        managerId: (await resolvePerson('managerId', 'Manager'))!,
        serviceAreaId,
        billingType: f.billingType,
        startDate: f.startDate || null,
      };
      return project ? api.updateProject(project.projectId, body) : api.createProject(body);
    },
    onSuccess: (p) => {
      toast(project ? 'Project saved' : `Project ${p.wbsL2} added`);
      invalidate();
      onSaved?.(p);
      onClose();
    },
  });

  const submit = (e: FormEvent) => { e.preventDefault(); save.mutate(); };
  const people = (list: typeof lk.partners) => list.map((p) => ({ id: p.personId, name: p.fullName, isActive: p.isActive }));

  return (
    <Modal title={project ? `Edit ${project.wbsL2}` : 'Add project'} onClose={onClose} wide
      footer={<>
        <button className="btn" type="button" onClick={onClose}>Cancel</button>
        <button className="btn btn-primary" form="project-form" disabled={save.isPending}>
          {save.isPending ? 'Saving…' : project ? 'Save changes' : 'Add project'}
        </button>
      </>}>
      <form id="project-form" className="form-grid" onSubmit={submit}>
        <Field label="WBS-L2">
          <input className="input" value={f.wbsL2} onChange={(e) => set('wbsL2')(e.target.value)} required maxLength={50} />
        </Field>
        <Picker label="Client" value={f.clientId} onChange={set('clientId')} options={lk.clients}
          newValue={newNames.clientId ?? ''} onNewValue={setNew('clientId')} />
        <Field label="WBS-L2 description" span>
          <input className="input" value={f.wbsDescription} onChange={(e) => set('wbsDescription')(e.target.value)} maxLength={500} />
        </Field>
        <Picker label="Partner" value={f.partnerId} onChange={set('partnerId')} options={people(lk.partners)}
          newValue={newNames.partnerId ?? ''} onNewValue={setNew('partnerId')} />
        <Picker label="Director" value={f.directorId} onChange={set('directorId')} options={people(lk.directors)} optional
          newValue={newNames.directorId ?? ''} onNewValue={setNew('directorId')} />
        <Picker label="Engagement manager" value={f.managerId} onChange={set('managerId')} options={people(lk.managers)}
          newValue={newNames.managerId ?? ''} onNewValue={setNew('managerId')} />
        <Picker label="Service area" value={f.serviceAreaId} onChange={set('serviceAreaId')} options={lk.serviceAreas} optional
          newValue={newNames.serviceAreaId ?? ''} onNewValue={setNew('serviceAreaId')} />

        <fieldset className="field field-span billing-choice">
          <legend className="field-label">Invoicing</legend>
          <label className={`choice ${f.billingType === 'Direct' ? 'is-on' : ''}`}>
            <input type="radio" name="billing" checked={f.billingType === 'Direct'} onChange={() => set('billingType')('Direct')} />
            <span><strong>We raise the invoice</strong><br />Tracked every month: pending, raised, invoice details.</span>
          </label>
          <label className={`choice ${f.billingType === 'Central' ? 'is-on' : ''}`}>
            <input type="radio" name="billing" checked={f.billingType === 'Central'} onChange={() => set('billingType')('Central')} />
            <span><strong>Invoiced centrally</strong><br />No invoice questions. Add recurring actions like timesheet approval.</span>
          </label>
        </fieldset>

        <Field label="Start date" hint="Invoice tracking starts from this month">
          <input className="input" type="date" value={f.startDate} onChange={(e) => set('startDate')(e.target.value)} />
        </Field>
      </form>
      <ErrorBox error={save.error} />
    </Modal>
  );
}

// =====================================================================
// Close project
// =====================================================================
export function CloseProjectModal({ project, onClose }: { project: ProjectListItem; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const [date, setDate] = useState(todayIso());
  const [reason, setReason] = useState('');
  const [cancelOpen, setCancelOpen] = useState(false);

  const close = useMutation({
    mutationFn: () => api.closeProject(project.projectId, { closedDate: date, reason: reason || null, cancelOpenItems: cancelOpen }),
    onSuccess: () => { toast(`${project.wbsL2} closed`); invalidate(); onClose(); },
  });

  return (
    <Modal title={`Close ${project.wbsL2}`} onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>Cancel</button>
        <button className="btn btn-danger" onClick={() => close.mutate()} disabled={close.isPending}>Close project</button>
      </>}>
      <p className="muted">Closed projects leave the monthly tracker but keep all their history. You can re-open them later.</p>
      <div className="form-grid">
        <Field label="Closed on"><input className="input" type="date" value={date} onChange={(e) => setDate(e.target.value)} /></Field>
        <Field label="Reason" span><input className="input" value={reason} onChange={(e) => setReason(e.target.value)} placeholder="e.g. Engagement completed" /></Field>
      </div>
      <label className="check">
        <input type="checkbox" checked={cancelOpen} onChange={(e) => setCancelOpen(e.target.checked)} />
        Cancel open action items and mark pending invoices as not required
      </label>
      {project.openActionItems > 0 && !cancelOpen && (
        <p className="note-warn">{project.openActionItems} open action item(s) will stay open until you complete them.</p>
      )}
      <ErrorBox error={close.error} />
    </Modal>
  );
}

// =====================================================================
// Invoice update for one month
// =====================================================================
export function InvoiceModal({ invoice, title, onClose }: { invoice: Invoice; title: string; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const [f, setF] = useState({
    status: invoice.status,
    invoiceNumber: invoice.invoiceNumber ?? '',
    invoiceAmount: invoice.invoiceAmount?.toString() ?? '',
    invoiceDate: invoice.invoiceDate ?? '',
    remarks: invoice.remarks ?? '',
  });

  const save = useMutation({
    mutationFn: () => api.updateInvoice(invoice.invoiceTrackingId, {
      status: f.status,
      invoiceNumber: f.invoiceNumber.trim() || null,
      invoiceAmount: f.invoiceAmount ? Number(f.invoiceAmount) : null,
      invoiceDate: f.invoiceDate || null,
      remarks: f.remarks.trim() || null,
    }),
    onSuccess: () => { toast(`Invoice marked ${invoiceLabel[f.status].toLowerCase()}`); invalidate(); onClose(); },
  });

  return (
    <Modal title={`${title} · ${monthLabel(invoice.periodMonth)}`} onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>Cancel</button>
        <button className="btn btn-primary" form="inv-form" disabled={save.isPending}>Save invoice status</button>
      </>}>
      <form id="inv-form" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        <div className="status-choices" role="radiogroup" aria-label="Invoice status">
          {INVOICE_STATUSES.map((s) => (
            <button type="button" key={s} role="radio" aria-checked={f.status === s}
              className={`status-choice inv-${s} ${f.status === s ? 'is-on' : ''}`}
              onClick={() => setF({ ...f, status: s })}>{invoiceLabel[s]}</button>
          ))}
        </div>
        <p className="muted small">
          Pending, To be raised and On hold keep an open action item for the manager. Raised or Not required closes it.
        </p>
        <div className="form-grid">
          <Field label="Invoice number" hint="Optional"><input className="input" value={f.invoiceNumber} onChange={(e) => setF({ ...f, invoiceNumber: e.target.value })} /></Field>
          <Field label="Amount (₹)" hint="Optional"><input className="input" type="number" step="0.01" min="0" value={f.invoiceAmount} onChange={(e) => setF({ ...f, invoiceAmount: e.target.value })} /></Field>
          <Field label="Invoice date" hint={f.status === 'Raised' ? 'Defaults to today if left blank' : 'Optional'}>
            <input className="input" type="date" value={f.invoiceDate} onChange={(e) => setF({ ...f, invoiceDate: e.target.value })} />
          </Field>
          <Field label="Remarks" span><textarea className="input" rows={3} value={f.remarks} onChange={(e) => setF({ ...f, remarks: e.target.value })} /></Field>
        </div>
      </form>
      <ErrorBox error={save.error} />
    </Modal>
  );
}

// =====================================================================
// Action item add / edit
// =====================================================================
export function ActionItemModal({ item, projectId, project, onClose }: {
  item?: ActionItem;
  projectId?: number;
  /** When opened from a project row: shows who/what it is for, its open items, and "Add and add another". */
  project?: ProjectListItem;
  onClose: () => void;
}) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const fixedProjectId = project?.projectId ?? projectId;
  const projects = useQuery({ queryKey: ['projects', 'picker'], queryFn: () => api.projects({ status: 'All' }), enabled: !fixedProjectId && !item });
  const existing = useQuery({
    queryKey: ['action-items', 'for-project', project?.projectId],
    queryFn: () => api.actionItems({ projectId: project!.projectId }),
    enabled: !!project && !item,
  });
  const blank = {
    projectId: String(item?.projectId ?? fixedProjectId ?? ''),
    title: item?.title ?? '',
    description: item?.description ?? '',
    status: (item?.status ?? 'Open') as ActionStatus,
    priority: (item?.priority ?? 'Normal') as Priority,
    dueDate: item?.dueDate ?? '',
  };
  const [f, setF] = useState(blank);
  const [keepOpen, setKeepOpen] = useState(false);
  const isInvoice = item?.source === 'Invoice';
  const lk = useLookups();
  // General bucket: no project, so ask who the task is allocated to (an existing manager or a new name).
  const isGeneral = item ? item.isGeneral : f.projectId === ALL;
  const [assignee, setAssignee] = useState(item?.isGeneral ? String(item.managerId) : '');
  const [newAssignee, setNewAssignee] = useState('');

  const save = useMutation({
    mutationFn: async () => {
      const common = {
        title: f.title.trim(), description: f.description.trim() || null,
        status: f.status, priority: f.priority, dueDate: f.dueDate || null,
      };
      if (isGeneral) {
        const personId = assignee === NEW
          ? (await api.createPerson({ fullName: newAssignee.trim(), email: null, role: 'Manager', isActive: true })).personId
          : Number(assignee);
        const body = { ...common, personId };
        return item ? api.updateGeneralAction(item.actionItemId, body) : api.createGeneralAction(body);
      }
      const body = { ...common, projectId: Number(f.projectId) };
      return item ? api.updateAction(item.actionItemId, body) : api.createAction(body);
    },
    onSuccess: (saved) => {
      toast(item ? 'Action item saved' : 'Action item added');
      invalidate();
      if (keepOpen) {
        // keep the project / allocation, due date and priority - in a call several items often share them
        if (saved.isGeneral) { setAssignee(String(saved.managerId)); setNewAssignee(''); }
        setF({ ...blank, projectId: f.projectId, dueDate: f.dueDate, priority: f.priority, title: '', description: '' });
        document.getElementById('act-title')?.focus();
      } else onClose();
    },
  });

  const pendingForProject = (existing.data ?? []);

  return (
    <Modal title={item ? 'Edit action item' : project ? `Add action item · ${project.wbsL2}` : 'Add action item'} onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>{keepOpen ? 'Done' : 'Cancel'}</button>
        {!item && (
          <button className="btn" form="act-form" disabled={save.isPending} onClick={() => setKeepOpen(true)}>
            Add and add another
          </button>
        )}
        <button className="btn btn-primary" form="act-form" disabled={save.isPending} onClick={() => setKeepOpen(false)}>
          {item ? 'Save changes' : 'Add action item'}
        </button>
      </>}>
      <form id="act-form" className="form-grid" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        {project && !item && (
          <div className="field-span project-context">
            <strong>{project.clientName}</strong> · {project.managerName}
            {project.wbsDescription && <span className="muted"> · {project.wbsDescription}</span>}
          </div>
        )}
        {!fixedProjectId && !item && (
          <Field label="Project (WBS-L2)" span>
            <select className="input" value={f.projectId} onChange={(e) => setF({ ...f, projectId: e.target.value })} required>
              <option value="">Select…</option>
              <option value={ALL}>All — general (not tied to a project)</option>
              {(projects.data ?? []).map((p) => (
                <option key={p.projectId} value={p.projectId}>{p.wbsL2} — {p.clientName} ({p.managerName}){p.status === 'Closed' ? ' · closed' : ''}</option>
              ))}
            </select>
          </Field>
        )}
        {isGeneral && (
          <div className="field-span">
            <Picker label="Allocate to" newLabel="person" value={assignee} onChange={setAssignee}
              options={lk.managers.map((m) => ({ id: m.personId, name: m.fullName, isActive: m.isActive }))}
              newValue={newAssignee} onNewValue={setNewAssignee} />
          </div>
        )}
        {item && !item.isGeneral && <p className="field-span muted small">{item.wbsL2} · {item.clientName} · {item.managerName}</p>}
        {item?.isGeneral && <p className="field-span muted small">General · not tied to a project</p>}
        <Field label="Action item" span>
          <input id="act-title" className="input" value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} required maxLength={300}
            placeholder="e.g. Send timesheet for approval" />
        </Field>
        <Field label="Details" span><textarea className="input" rows={2} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} /></Field>
        <Field label="Due date"><input className="input" type="date" value={f.dueDate} onChange={(e) => setF({ ...f, dueDate: e.target.value })} /></Field>
        <Field label="Priority">
          <select className="input" value={f.priority} onChange={(e) => setF({ ...f, priority: e.target.value as Priority })}>
            <option>Low</option><option>Normal</option><option>High</option>
          </select>
        </Field>
        <Field label="Status" hint={isInvoice ? 'Done marks the invoice raised; Cancelled marks it not required.' : undefined}>
          <select className="input" value={f.status} onChange={(e) => setF({ ...f, status: e.target.value as ActionStatus })}>
            {ACTION_STATUSES.map((s) => <option key={s} value={s}>{actionLabel[s]}</option>)}
          </select>
        </Field>
      </form>
      <ErrorBox error={save.error} />

      {project && !item && (
        <div className="existing-items">
          <h3>Already open for this WBS-L2 ({pendingForProject.length})</h3>
          {existing.isLoading ? <p className="muted small">Loading…</p>
            : pendingForProject.length === 0 ? <p className="muted small">None.</p> : (
              <ul className="list">
                {pendingForProject.map((a) => (
                  <li key={`${a.isGeneral ? 'g' : 'p'}${a.actionItemId}`} className="list-row list-row-top">
                    <div className="grow">
                      {a.title}
                      {a.dueDate && <div className={`sub ${a.isOverdue ? 'text-overdue' : ''}`}>Due {fmtDate(a.dueDate)}</div>}
                      <ProgressCell item={a} compact />
                    </div>
                    <ActionStatusSelect item={a} />
                  </li>
                ))}
              </ul>
            )}
        </div>
      )}
    </Modal>
  );
}

// =====================================================================
// Recurring action template
// =====================================================================
export function RecurringModal({ projectId, item, onClose }: { projectId: number; item?: RecurringAction; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const thisMonth = todayIso().slice(0, 7);
  const [f, setF] = useState({
    title: item?.title ?? '',
    description: item?.description ?? '',
    frequency: item?.frequency ?? 'Monthly',
    dueDay: String(item?.dueDay ?? 5),
    startMonth: item?.startMonth ?? thisMonth,
    endMonth: item?.endMonth ?? '',
    isActive: item?.isActive ?? true,
  });

  const save = useMutation({
    mutationFn: () => {
      const body = {
        projectId, title: f.title.trim(), description: f.description.trim() || null,
        frequency: f.frequency as 'Monthly' | 'Quarterly', dueDay: Number(f.dueDay),
        startMonth: f.startMonth, endMonth: f.endMonth || null, isActive: f.isActive,
      };
      return item ? api.updateRecurring(item.recurringActionId, body) : api.createRecurring(body);
    },
    onSuccess: () => { toast('Recurring action saved'); invalidate(); onClose(); },
  });

  return (
    <Modal title={item ? 'Edit recurring action' : 'Add recurring action'} onClose={onClose}
      footer={<>
        <button className="btn" onClick={onClose}>Cancel</button>
        <button className="btn btn-primary" form="rec-form" disabled={save.isPending}>Save recurring action</button>
      </>}>
      <p className="muted small">Creates a new action item for the engagement manager every period, e.g. “Send timesheet for approval”.</p>
      <form id="rec-form" className="form-grid" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        <Field label="Action" span><input className="input" value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} required maxLength={300} /></Field>
        <Field label="Repeats">
          <select className="input" value={f.frequency} onChange={(e) => setF({ ...f, frequency: e.target.value as 'Monthly' | 'Quarterly' })}>
            <option>Monthly</option><option>Quarterly</option>
          </select>
        </Field>
        <Field label="Due on day" hint="1–28 of the month">
          <input className="input" type="number" min={1} max={28} value={f.dueDay} onChange={(e) => setF({ ...f, dueDay: e.target.value })} required />
        </Field>
        <Field label="From month"><input className="input" type="month" value={f.startMonth} onChange={(e) => setF({ ...f, startMonth: e.target.value })} required /></Field>
        <Field label="Until month" hint="Optional"><input className="input" type="month" value={f.endMonth} onChange={(e) => setF({ ...f, endMonth: e.target.value })} /></Field>
        <Field label="Details" span><textarea className="input" rows={2} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} /></Field>
        {item && (
          <label className="check field-span">
            <input type="checkbox" checked={f.isActive} onChange={(e) => setF({ ...f, isActive: e.target.checked })} /> Active
          </label>
        )}
      </form>
      <ErrorBox error={save.error} />
    </Modal>
  );
}

// =====================================================================
// Inline status changer for action items (used in lists)
// =====================================================================
export function ActionStatusSelect({ item }: { item: ActionItem }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const m = useMutation({
    mutationFn: (s: ActionStatus) => api.setActionStatus(item.actionItemId, s, item.isGeneral),
    onSuccess: (a) => { toast(`Marked ${actionLabel[a.status].toLowerCase()}`); invalidate(); },
    onError: (e) => toast((e as Error).message, 'err'),
  });
  return (
    <select className={`input input-compact act-select act-${item.isOverdue ? 'overdue' : item.status}`}
      value={item.status} disabled={m.isPending}
      onChange={(e) => m.mutate(e.target.value as ActionStatus)} aria-label={`Status of ${item.title}`}>
      {ACTION_STATUSES.map((s) => <option key={s} value={s}>{actionLabel[s]}</option>)}
    </select>
  );
}

export function DueCell({ item }: { item: ActionItem }) {
  if (!item.dueDate) return <span className="muted">—</span>;
  return <span className={item.isOverdue ? 'text-overdue' : ''}>{fmtDate(item.dueDate)}</span>;
}

export const invoiceStatusOptions = INVOICE_STATUSES.map((s) => ({ value: s as InvoiceStatus, label: invoiceLabel[s] }));
