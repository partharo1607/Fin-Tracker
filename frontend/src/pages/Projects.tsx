import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '../api';
import { fmtAmount, fmtDate, monthLabel } from '../format';
import { toParams } from '../hooks';
import type { ProjectListItem } from '../types';
import { Empty, ErrorBox, FilterBar, Loading, Modal, usePersistentState, useToast, type Filters } from '../components/ui';
import { CloseProjectModal, ProjectModal, useInvalidateAll } from '../components/forms';
import { ProjectActionsModal } from '../components/ProjectActions';

const thisMonthKey = () => new Date().toISOString().slice(0, 7);
const dismissKey = () => `invoice-actions-dismissed-${thisMonthKey()}`;
const wasDismissed = () => { try { return sessionStorage.getItem(dismissKey()) === '1'; } catch { return false; } };

/** Asks (once per visit) whether to create this month's invoice action items, only if some are missing. */
function InvoiceActionsPrompt() {
  const [dismissed, setDismissed] = useState(wasDismissed);
  const invalidate = useInvalidateAll();
  const toast = useToast();
  const missing = useQuery({ queryKey: ['projects', 'missing-invoice-actions'], queryFn: api.missingInvoiceActions });
  const create = useMutation({
    mutationFn: api.createInvoiceActions,
    onSuccess: (r) => { invalidate(); toast(`Created invoice tracking and ${r.created} action item(s)`); close(); },
  });
  const close = () => {
    try { sessionStorage.setItem(dismissKey(), '1'); } catch { /* ignore */ }
    setDismissed(true);
  };

  if (dismissed || !missing.data || missing.data.count === 0) return null;
  return (
    <Modal title="Create invoice action items?" onClose={close} footer={
      <>
        <button className="btn btn-ghost" onClick={close} disabled={create.isPending}>No, not now</button>
        <button className="btn btn-primary" onClick={() => create.mutate()} disabled={create.isPending}>Yes, create</button>
      </>
    }>
      <p>Invoice tracking and invoice action items for {monthLabel(thisMonthKey())} haven’t been created yet ({missing.data.count} pending). Create them now?</p>
      <ErrorBox error={create.error} />
    </Modal>
  );
}

export default function ProjectsPage() {
  const [filters, setFilters] = usePersistentState<Filters & { status?: string; billingType?: string }>('projects-filters', {});
  const [adding, setAdding] = useState(false);
  const [editing, setEditing] = useState<ProjectListItem | null>(null);
  const [closing, setClosing] = useState<ProjectListItem | null>(null);
  const [actionsFor, setActionsFor] = useState<ProjectListItem | null>(null);

  const q = useQuery({
    queryKey: ['projects', filters],
    queryFn: () => api.projects(toParams(filters as Record<string, string | undefined>)),
  });
  const rows = q.data ?? [];

  return (
    <div className="page page-wide">
      <header className="page-head">
        <div>
          <h1>Projects</h1>
          <p className="lede">Every WBS-L2 and how it is invoiced. Filter by manager and open each row’s action items to review, update and add.</p>
        </div>
        <div className="head-actions">
          <button className="btn btn-primary" onClick={() => setAdding(true)}>Add project</button>
        </div>
      </header>

      <FilterBar value={filters} onChange={setFilters} twoRows>
        <select className="input" value={filters.billingType ?? ''} aria-label="Invoicing"
          onChange={(e) => setFilters({ ...filters, billingType: e.target.value || undefined })}>
          <option value="">Direct and central</option>
          <option value="Direct">We invoice</option>
          <option value="Central">Invoiced centrally</option>
        </select>
        <select className="input" value={filters.status ?? 'Active'} aria-label="Status"
          onChange={(e) => setFilters({ ...filters, status: e.target.value })}>
          <option value="Active">Active</option>
          <option value="Closed">Closed</option>
          <option value="All">Active and closed</option>
        </select>
      </FilterBar>

      <ErrorBox error={q.error} />
      {q.isLoading ? <Loading /> : rows.length === 0 ? (
        <Empty title="No projects match these filters">
          <p>Add a project, or import your tracker from <Link to="/excel">Import &amp; export</Link>.</p>
        </Empty>
      ) : (
        <div>
          <p className="muted small" style={{ margin: '0 0 8px' }}>{rows.length} project(s)</p>
          <div className="table-wrap">
          <table className="table table-compact table-projects">
            <thead>
              <tr>
                <th>WBS-L2</th><th>Client</th><th>Partner</th><th>Manager</th>
                <th>Service area</th><th className="num">NSR</th><th className="num">WIP</th><th className="num">Open</th><th aria-label="Actions" />
              </tr>
            </thead>
            <tbody>
              {rows.map((p) => (
                <tr key={p.projectId} className={p.status === 'Closed' ? 'row-closed' : ''}>
                  <td>
                    <Link className="wbs" to={`/projects/${p.projectId}`}>{p.wbsL2}</Link>
                    {p.wbsDescription && <div className="sub">{p.wbsDescription}</div>}
                    {p.status === 'Closed' && <div className="sub">Closed {fmtDate(p.closedDate)}</div>}
                  </td>
                  <td>{p.clientName}</td>
                  <td>{p.partnerName}</td>
                  <td>{p.managerName}</td>
                  <td>{p.serviceArea ?? <span className="muted">—</span>}</td>
                  <td className="num num-text">
                    {p.nsr !== null && p.nsr !== undefined ? fmtAmount(p.nsr) : <span className="muted">—</span>}
                  </td>
                  <td className={`num num-text ${p.wip !== null && p.wip !== undefined ? (p.wip < 0 ? 'wip-neg' : p.wip > 0 ? 'wip-pos' : '') : ''}`}>
                    {p.wip !== null && p.wip !== undefined ? fmtAmount(p.wip) : <span className="muted">—</span>}
                  </td>
                  <td className="num">
                    {p.openActionItems > 0
                      ? <button className="count-btn" onClick={() => setActionsFor(p)} title="View and update action items">{p.openActionItems}</button>
                      : <span className="muted">0</span>}
                  </td>
                  <td className="row-actions">
                    <div className="row-actions-stack">
                      <button className="btn btn-small btn-add-action" onClick={() => setActionsFor(p)}>
                        Actions{p.openActionItems > 0 && <span className="btn-count">{p.openActionItems}</span>}
                      </button>
                      <div className="row-actions-sub">
                        <button className="btn btn-small btn-ghost" onClick={() => setEditing(p)}>Edit</button>
                        {p.status === 'Active' && <button className="btn btn-small btn-ghost" onClick={() => setClosing(p)}>Close</button>}
                      </div>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          </div>
        </div>
      )}

      <InvoiceActionsPrompt />
      {adding && <ProjectModal onClose={() => setAdding(false)} />}
      {editing && <ProjectModal project={editing} onClose={() => setEditing(null)} />}
      {closing && <CloseProjectModal project={closing} onClose={() => setClosing(null)} />}
      {actionsFor && <ProjectActionsModal project={actionsFor} onClose={() => setActionsFor(null)} />}
    </div>
  );
}
