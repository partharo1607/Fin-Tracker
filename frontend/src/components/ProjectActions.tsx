import { useState, type FormEvent } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '../api';
import { fmtDate, fmtDateTime } from '../format';
import type { ActionItem, Priority, ProjectListItem } from '../types';
import { CentralBadge, ErrorBox, Modal, useToast } from './ui';
import { ActionStatusSelect, useInvalidateAll } from './forms';
import { ProgressCell } from './Progress';

/**
 * Everything about one WBS-L2's action items in a single panel:
 * view pending items, change status, record progress, edit, and add new ones.
 * The owner of every item is the WBS-L2's engagement manager (taken from the project).
 */
export function ProjectActionsModal({ project, onClose }: { project: ProjectListItem; onClose: () => void }) {
  const [showDone, setShowDone] = useState(false);
  const q = useQuery({
    queryKey: ['action-items', 'for-project', project.projectId, 'all'],
    queryFn: () => api.actionItems({ projectId: project.projectId, status: 'all' }),
  });

  const all = q.data ?? [];
  const pending = all.filter((a) => a.status === 'Open' || a.status === 'InProgress');
  const done = all.filter((a) => a.status === 'Done' || a.status === 'Cancelled');
  const overdue = pending.filter((a) => a.isOverdue).length;

  return (
    <Modal title={`Action items · ${project.wbsL2}`} onClose={onClose} wide
      footer={<button className="btn" onClick={onClose}>Close</button>}>
      <div className="pa-context">
        <div>
          <strong>{project.clientName}</strong>
          {project.wbsDescription && <span className="muted"> · {project.wbsDescription}</span>}
        </div>
        <div className="pa-owner">
          Owner <strong>{project.managerName}</strong>
          {project.billingType === 'Central' && <CentralBadge />}
        </div>
      </div>

      <AddEntry project={project} />
      <GeneralUpdatesList projectId={project.projectId} />

      <section className="pa-section">
        <h3>
          Pending <span className="count">{pending.length}</span>
          {overdue > 0 && <span className="text-overdue small"> · {overdue} overdue</span>}
        </h3>
        <ErrorBox error={q.error} />
        {q.isLoading ? <p className="muted small">Loading…</p>
          : pending.length === 0 ? <p className="muted small">Nothing pending for this WBS-L2.</p>
            : <ul className="pa-list">{pending.map((a) => <ActionRow key={a.actionItemId} item={a} />)}</ul>}
      </section>

      {done.length > 0 && (
        <section className="pa-section">
          <button className="link-btn" onClick={() => setShowDone(!showDone)}>
            {showDone ? 'Hide' : 'Show'} {done.length} done or cancelled
          </button>
          {showDone && <ul className="pa-list is-done">{done.map((a) => <ActionRow key={a.actionItemId} item={a} />)}</ul>}
        </section>
      )}
    </Modal>
  );
}

// ---------------------------------------------------------------- add: action item or update
function AddEntry({ project }: { project: ProjectListItem }) {
  const [kind, setKind] = useState<'action' | 'update'>('action');

  return (
    <div className="pa-entry">
      <div className="pa-kind" role="radiogroup" aria-label="What do you want to add?">
        <label className="check inline">
          <input type="radio" name="pa-kind" checked={kind === 'action'}
            onChange={() => setKind('action')} /> Action item
        </label>
        <label className="check inline">
          <input type="radio" name="pa-kind" checked={kind === 'update'} onChange={() => setKind('update')} /> Update
        </label>
      </div>
      {kind === 'action' ? <AddActionForm project={project} /> : <AddUpdateForm project={project} />}
    </div>
  );
}

function AddUpdateForm({ project }: { project: ProjectListItem }) {
  const toast = useToast();
  const qc = useQueryClient();
  const [text, setText] = useState('');

  const add = useMutation({
    mutationFn: () => api.addGeneralUpdate(project.projectId, text.trim()),
    onSuccess: () => {
      toast('Update saved');
      setText('');
      qc.invalidateQueries({ queryKey: ['general-updates', project.projectId] });
    },
  });

  const submit = (e: FormEvent) => { e.preventDefault(); if (text.trim()) add.mutate(); };

  return (
    <form className="note-form" onSubmit={submit}>
      <textarea className="input" rows={3} maxLength={2000} value={text} onChange={(e) => setText(e.target.value)}
        placeholder={`Update for ${project.wbsL2} (saved with today's date and time)`} aria-label="Update description" />
      <div className="note-form-row">
        <button className="btn btn-primary" disabled={!text.trim() || add.isPending}>{add.isPending ? 'Saving…' : 'Add update'}</button>
      </div>
      <ErrorBox error={add.error} />
    </form>
  );
}

function GeneralUpdatesList({ projectId }: { projectId: number }) {
  const q = useQuery({ queryKey: ['general-updates', projectId], queryFn: () => api.generalUpdates(projectId) });
  const [all, setAll] = useState(false);
  const items = q.data ?? [];
  if (items.length === 0) return null;
  const shown = all ? items : items.slice(0, 3);

  return (
    <section className="pa-section">
      <h3>Updates <span className="count">{items.length}</span></h3>
      <ol className="timeline">
        {shown.map((u) => (
          <li key={u.generalUpdateId}>
            <time>{fmtDateTime(u.createdAt)}</time>
            <p>{u.updateText}</p>
          </li>
        ))}
      </ol>
      {items.length > 3 && (
        <button className="link-btn small" onClick={() => setAll(!all)}>{all ? 'Show fewer' : `Show all ${items.length}`}</button>
      )}
    </section>
  );
}

// ---------------------------------------------------------------- add action item
function AddActionForm({ project }: { project: ProjectListItem }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const [title, setTitle] = useState('');
  const [dueDate, setDueDate] = useState('');
  const [priority, setPriority] = useState<Priority>('Normal');

  const add = useMutation({
    mutationFn: () => api.createAction({
      projectId: project.projectId, title: title.trim(), description: null,
      status: 'Open', priority, dueDate: dueDate || null,
    }),
    onSuccess: () => {
      toast(`Action item added for ${project.managerName}`);
      setTitle('');                       // keep due date and priority for the next one
      invalidate();
      document.getElementById('pa-new-title')?.focus();
    },
  });

  const submit = (e: FormEvent) => { e.preventDefault(); if (title.trim()) add.mutate(); };

  return (
    <form className="pa-add" onSubmit={submit}>
      <label className="field pa-add-title">
        <span className="field-label">New action item for {project.managerName}</span>
        <input id="pa-new-title" className="input" value={title} onChange={(e) => setTitle(e.target.value)}
          maxLength={300} placeholder="e.g. Send timesheet for approval" autoFocus />
      </label>
      <label className="field">
        <span className="field-label">Due date</span>
        <input className="input" type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
      </label>
      <label className="field">
        <span className="field-label">Priority</span>
        <select className="input" value={priority} onChange={(e) => setPriority(e.target.value as Priority)}>
          <option>Low</option><option>Normal</option><option>High</option>
        </select>
      </label>
      <button className="btn btn-primary pa-add-btn" disabled={!title.trim() || add.isPending}>
        {add.isPending ? 'Adding…' : 'Add action item'}
      </button>
      {add.error && <div className="pa-add-error"><ErrorBox error={add.error} /></div>}
    </form>
  );
}

// ---------------------------------------------------------------- one item
function ActionRow({ item }: { item: ActionItem }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const [editing, setEditing] = useState(false);
  const [f, setF] = useState({ title: item.title, dueDate: item.dueDate ?? '', priority: item.priority });
  const isInvoice = item.source === 'Invoice';

  const save = useMutation({
    mutationFn: () => api.updateAction(item.actionItemId, {
      projectId: item.projectId,
      title: isInvoice ? item.title : f.title.trim(),
      description: item.description,
      status: item.status,
      priority: f.priority,
      dueDate: f.dueDate || null,
    }),
    onSuccess: () => { toast('Action item saved'); setEditing(false); invalidate(); },
    onError: (e) => toast((e as Error).message, 'err'),
  });

  const startEdit = () => {
    setF({ title: item.title, dueDate: item.dueDate ?? '', priority: item.priority });
    setEditing(true);
  };

  return (
    <li className={`pa-item ${item.isOverdue ? 'is-overdue' : ''}`}>
      <div className="pa-item-main">
        {editing ? (
          <div className="pa-edit">
            <input className="input input-compact" value={f.title} disabled={isInvoice} maxLength={300}
              onChange={(e) => setF({ ...f, title: e.target.value })} aria-label="Action item" />
            <div className="pa-edit-row">
              <input className="input input-compact" type="date" value={f.dueDate}
                onChange={(e) => setF({ ...f, dueDate: e.target.value })} aria-label="Due date" />
              <select className="input input-compact" value={f.priority}
                onChange={(e) => setF({ ...f, priority: e.target.value as Priority })} aria-label="Priority">
                <option>Low</option><option>Normal</option><option>High</option>
              </select>
              <button className="btn btn-small btn-primary" disabled={(!isInvoice && !f.title.trim()) || save.isPending}
                onClick={() => save.mutate()}>Save</button>
              <button className="btn btn-small btn-ghost" onClick={() => setEditing(false)}>Cancel</button>
            </div>
            {isInvoice && <p className="muted small">Invoice follow-up text is set from the invoice status. You can change the due date and priority.</p>}
          </div>
        ) : (
          <>
            <p className="pa-title">
              {item.priority === 'High' && <span className="prio" title="High priority">!</span>}
              {item.title}
            </p>
            <p className="sub">
              <span className={`src src-${item.source}`}>{item.source === 'Manual' ? 'One-off' : item.source}</span>
              {' · '}
              {item.dueDate
                ? <span className={item.isOverdue ? 'text-overdue' : ''}>Due {fmtDate(item.dueDate)}</span>
                : 'No due date'}
              {item.completedDate && <> · Completed {fmtDate(item.completedDate)}</>}
            </p>
          </>
        )}
        <ProgressCell item={item} compact />
      </div>
      <div className="pa-item-side">
        <ActionStatusSelect item={item} />
        {!editing && <button className="btn btn-small btn-ghost" onClick={startEdit}>Edit</button>}
      </div>
    </li>
  );
}
