import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '../api';
import { fmtAmount, fmtDate, monthLabel, todayIso } from '../format';
import type { ActionItem, Invoice, RecurringAction } from '../types';
import { CentralBadge, Empty, ErrorBox, InvoicePill, Loading, useToast } from '../components/ui';
import { ProgressCell } from '../components/Progress';
import {
  ActionItemModal, ActionStatusSelect, CloseProjectModal, DueCell, InvoiceModal, ProjectModal, RecurringModal, useInvalidateAll,
} from '../components/forms';

export default function ProjectDetailPage() {
  const id = Number(useParams().id);
  const navigate = useNavigate();
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const q = useQuery({ queryKey: ['project', id], queryFn: () => api.project(id) });

  const [modal, setModal] = useState<
    | { kind: 'edit' } | { kind: 'close' }
    | { kind: 'invoice'; invoice: Invoice }
    | { kind: 'action'; item?: ActionItem }
    | { kind: 'recurring'; item?: RecurringAction }
    | null>(null);
  const [showDone, setShowDone] = useState(false);
  const [note, setNote] = useState('');
  const [noteDate, setNoteDate] = useState(todayIso());

  const addNote = useMutation({
    mutationFn: () => api.addNote(id, { noteDate, noteText: note }),
    onSuccess: () => { setNote(''); invalidate(); toast('Note added'); },
  });
  const delNote = useMutation({ mutationFn: api.deleteNote, onSuccess: () => invalidate() });
  const reopen = useMutation({ mutationFn: () => api.reopenProject(id), onSuccess: () => { invalidate(); toast('Project re-opened'); } });
  const del = useMutation({
    mutationFn: () => api.deleteProject(id),
    onSuccess: () => { invalidate(); toast('Project deleted'); navigate('/projects'); },
    onError: (e) => toast((e as Error).message, 'err'),
  });
  const delRecurring = useMutation({ mutationFn: api.deleteRecurring, onSuccess: () => invalidate() });
  const delAction = useMutation({
    mutationFn: (id: number) => api.deleteAction(id), onSuccess: () => invalidate(), onError: (e) => toast((e as Error).message, 'err'),
  });

  if (q.isLoading) return <div className="page"><Loading /></div>;
  if (q.error || !q.data) return <div className="page"><ErrorBox error={q.error ?? 'Project not found'} /></div>;

  const { project: p, invoices, actionItems, recurringActions, notes, closureReason } = q.data;
  const openItems = actionItems.filter((a) => a.status === 'Open' || a.status === 'InProgress');
  const doneItems = actionItems.filter((a) => a.status === 'Done' || a.status === 'Cancelled');

  return (
    <div className="page">
      <p className="crumbs"><Link to="/projects">Projects</Link> / {p.wbsL2}</p>
      <header className="page-head">
        <div>
          <h1 className="wbs-title">{p.wbsL2}</h1>
          <p className="lede">{p.clientName}{p.wbsDescription ? ` — ${p.wbsDescription}` : ''}</p>
          <div className="tags">
            {p.billingType === 'Central' ? <CentralBadge /> : <span className="pill pill-direct">We invoice</span>}
            {p.status === 'Closed' && <span className="pill pill-muted">Closed {fmtDate(p.closedDate)}{closureReason ? ` · ${closureReason}` : ''}</span>}
          </div>
        </div>
        <div className="head-actions">
          <button className="btn" onClick={() => setModal({ kind: 'edit' })}>Edit project</button>
          {p.status === 'Active'
            ? <button className="btn" onClick={() => setModal({ kind: 'close' })}>Close project</button>
            : <button className="btn" onClick={() => reopen.mutate()}>Re-open project</button>}
        </div>
      </header>

      <dl className="facts">
        <div><dt>Engagement manager</dt><dd>{p.managerName}</dd></div>
        <div><dt>Director</dt><dd>{p.directorName ?? '—'}</dd></div>
        <div><dt>Partner</dt><dd>{p.partnerName}</dd></div>
        <div><dt>Service area</dt><dd>{p.serviceArea ?? '—'}</dd></div>
        <div><dt>Start date</dt><dd>{p.startDate ? fmtDate(p.startDate) : '—'}</dd></div>
      </dl>

      {/* ---------------- Action items ---------------- */}
      <section className="panel">
        <header className="panel-head">
          <h2>Action items <span className="count">{openItems.length} open</span></h2>
          <div className="head-actions">
            <button className="btn btn-small" onClick={() => setModal({ kind: 'recurring' })}>Add recurring</button>
            <button className="btn btn-small btn-primary" onClick={() => setModal({ kind: 'action' })}>Add action item</button>
          </div>
        </header>
        {openItems.length === 0 ? <Empty title="No open action items" /> : (
          <ActionTable items={openItems} onEdit={(a) => setModal({ kind: 'action', item: a })} onDelete={(a) => delAction.mutate(a.actionItemId)} />
        )}
        {doneItems.length > 0 && (
          <>
            <button className="link-btn" onClick={() => setShowDone(!showDone)}>
              {showDone ? 'Hide' : 'Show'} {doneItems.length} completed or cancelled
            </button>
            {showDone && <ActionTable items={doneItems} onEdit={(a) => setModal({ kind: 'action', item: a })} onDelete={(a) => delAction.mutate(a.actionItemId)} />}
          </>
        )}

        {recurringActions.length > 0 && (
          <div className="recurring">
            <h3>Recurring</h3>
            <ul className="list">
              {recurringActions.map((r) => (
                <li key={r.recurringActionId} className={`list-row ${r.isActive ? '' : 'is-off'}`}>
                  <div>
                    {r.title}
                    <div className="sub">
                      {r.frequency}, due on day {r.dueDay} · from {monthLabel(r.startMonth)}{r.endMonth ? ` to ${monthLabel(r.endMonth)}` : ''}
                      {!r.isActive && ' · stopped'}
                    </div>
                  </div>
                  <div className="row-actions">
                    <button className="btn btn-small btn-ghost" onClick={() => setModal({ kind: 'recurring', item: r })}>Edit</button>
                    {r.isActive && <button className="btn btn-small btn-ghost" onClick={() => delRecurring.mutate(r.recurringActionId)}>Stop</button>}
                  </div>
                </li>
              ))}
            </ul>
          </div>
        )}
      </section>

      <div className="two-col">
        {/* ---------------- Monthly invoices ---------------- */}
        <section className="panel">
          <header className="panel-head"><h2>Monthly invoices</h2></header>
          {p.billingType === 'Central' && (
            <p className="central-note">This WBS-L2 is invoiced centrally, so there is nothing to raise. Track what you need to do as action items.</p>
          )}
          {invoices.length === 0 ? (p.billingType === 'Direct' && <Empty title="No months tracked yet" />) : (
            <table className="table table-compact">
              <thead><tr><th>Month</th><th>Status</th><th>Invoice</th><th className="num">Amount</th><th aria-label="Edit" /></tr></thead>
              <tbody>
                {invoices.map((i) => (
                  <tr key={i.invoiceTrackingId}>
                    <td>{monthLabel(i.periodMonth)}</td>
                    <td><InvoicePill status={i.status} /></td>
                    <td className="small">{i.invoiceNumber ? `#${i.invoiceNumber}` : ''}{i.invoiceDate ? <div className="muted">{fmtDate(i.invoiceDate)}</div> : null}{i.remarks && <div className="muted">{i.remarks}</div>}</td>
                    <td className="num num-text">{fmtAmount(i.invoiceAmount)}</td>
                    <td className="row-actions"><button className="btn btn-small btn-ghost" onClick={() => setModal({ kind: 'invoice', invoice: i })}>Update</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        {/* ---------------- Notes ---------------- */}
        <section className="panel">
          <header className="panel-head"><h2>Notes</h2></header>
          <form className="note-form" onSubmit={(e) => { e.preventDefault(); if (note.trim()) addNote.mutate(); }}>
            <textarea className="input" rows={2} placeholder="What did the manager say?" value={note} onChange={(e) => setNote(e.target.value)} aria-label="New note" />
            <div className="note-form-row">
              <input className="input input-compact" type="date" value={noteDate} onChange={(e) => setNoteDate(e.target.value)} aria-label="Note date" />
              <button className="btn btn-small btn-primary" disabled={!note.trim() || addNote.isPending}>Add note</button>
            </div>
          </form>
          <ErrorBox error={addNote.error} />
          {notes.length === 0 ? <p className="muted small">No notes yet.</p> : (
            <ol className="timeline">
              {notes.map((n) => (
                <li key={n.noteId}>
                  <time>{fmtDate(n.noteDate)}</time>
                  <p>{n.noteText}</p>
                  <button className="link-btn small" onClick={() => delNote.mutate(n.noteId)} aria-label="Delete note">Delete</button>
                </li>
              ))}
            </ol>
          )}
        </section>
      </div>

      <section className="danger-zone">
        <p className="muted small">Added this WBS-L2 by mistake? Deleting removes it and all its history permanently. To finish a project, close it instead.</p>
        <button className="btn btn-small btn-danger-ghost" onClick={() => {
          if (confirm(`Delete ${p.wbsL2} and all its history? This cannot be undone.`)) del.mutate();
        }}>Delete project</button>
      </section>

      {modal?.kind === 'edit' && <ProjectModal project={p} onClose={() => setModal(null)} />}
      {modal?.kind === 'close' && <CloseProjectModal project={p} onClose={() => setModal(null)} />}
      {modal?.kind === 'invoice' && <InvoiceModal invoice={modal.invoice} title={p.wbsL2} onClose={() => setModal(null)} />}
      {modal?.kind === 'action' && <ActionItemModal item={modal.item} projectId={id} onClose={() => setModal(null)} />}
      {modal?.kind === 'recurring' && <RecurringModal projectId={id} item={modal.item} onClose={() => setModal(null)} />}
    </div>
  );
}

function ActionTable({ items, onEdit, onDelete }: { items: ActionItem[]; onEdit: (a: ActionItem) => void; onDelete: (a: ActionItem) => void }) {
  return (
    <table className="table table-compact">
      <thead><tr><th>Action item</th><th className="col-progress">Progress</th><th>Type</th><th>Due</th><th>Status</th><th aria-label="Actions" /></tr></thead>
      <tbody>
        {items.map((a) => (
          <tr key={a.actionItemId}>
            <td>
              {a.priority === 'High' && <span className="prio" title="High priority">!</span>}
              {a.title}
              {a.description && <div className="sub">{a.description}</div>}
            </td>
            <td className="col-progress"><ProgressCell item={a} /></td>
            <td><span className={`src src-${a.source}`}>{a.source === 'Invoice' ? 'Invoice' : a.source === 'Recurring' ? 'Recurring' : 'One-off'}</span></td>
            <td><DueCell item={a} /></td>
            <td><ActionStatusSelect item={a} /></td>
            <td className="row-actions">
              <button className="btn btn-small btn-ghost" onClick={() => onEdit(a)}>Edit</button>
              {a.source !== 'Invoice' && (
                <button className="btn btn-small btn-ghost" onClick={() => confirm('Delete this action item?') && onDelete(a)}>Delete</button>
              )}
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
