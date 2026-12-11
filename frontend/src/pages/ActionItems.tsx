import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api, downloads } from '../api';
import type { ActionItem } from '../types';
import { Empty, ErrorBox, FilterBar, Loading, MultiSelect, useLookups, usePersistentState } from '../components/ui';
import { ActionItemModal, ActionStatusSelect, DueCell } from '../components/forms';
import { ProgressCell } from '../components/Progress';

interface ActionFilters {
  search?: string;
  partnerIds: string[];
  managerIds: string[];
  clientIds: string[];
  statuses: string[];
  sources: string[];
}

// Nothing ticked = no filter on that field. Statuses start as Open + In progress (the old "pending" view).
const DEFAULT_FILTERS: ActionFilters = {
  partnerIds: [], managerIds: [], clientIds: [], statuses: ['Open', 'InProgress'], sources: [],
};

const STATUS_OPTIONS = [
  { value: 'Open', label: 'Open' },
  { value: 'InProgress', label: 'In progress' },
  { value: 'Done', label: 'Done' },
  { value: 'Cancelled', label: 'Cancelled' },
];

const TYPE_OPTIONS = [
  { value: 'Invoice', label: 'Invoice follow-ups' },
  { value: 'Recurring', label: 'Recurring' },
  { value: 'Manual', label: 'One-off' },
  { value: 'General', label: 'General (no project)' },
];

export default function ActionItemsPage() {
  const [search, setSearch] = useSearchParams();
  const overdue = search.get('overdue') === '1';
  const [saved, setFilters] = usePersistentState<ActionFilters>('actions-filters-v2', DEFAULT_FILTERS);
  const filters = { ...DEFAULT_FILTERS, ...saved };
  const lk = useLookups();
  const [adding, setAdding] = useState(false);
  const [editing, setEditing] = useState<ActionItem | null>(null);

  const csv = (v: string[]) => (v.length ? v.join(',') : undefined);
  const params = {
    search: filters.search || undefined,
    partnerIds: csv(filters.partnerIds),
    managerIds: csv(filters.managerIds),
    clientIds: csv(filters.clientIds),
    status: csv(filters.statuses) ?? 'all',
    source: csv(filters.sources),
    overdue: overdue ? 'true' : undefined,
  };
  const q = useQuery({ queryKey: ['action-items', params], queryFn: () => api.actionItems(params) });
  const items = q.data ?? [];
  const set = <K extends keyof ActionFilters>(k: K) => (v: ActionFilters[K]) => setFilters({ ...filters, [k]: v });
  const personOptions = (list: { personId: number; fullName: string }[]) => list.map((p) => ({ value: String(p.personId), label: p.fullName }));

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Action items</h1>
          <p className="lede">What is pending, for which client, with which engagement manager.</p>
        </div>
        <div className="head-actions">
          <a className="btn" href={downloads.actionItems(params)}>Download (Excel)</a>
          <button className="btn btn-primary" onClick={() => setAdding(true)}>Add action item</button>
        </div>
      </header>

      <FilterBar value={{ search: filters.search }} onChange={(f) => set('search')(f.search)} show={['search']}>
        <MultiSelect label="Partner" allLabel="All partners" value={filters.partnerIds} onChange={set('partnerIds')}
          options={personOptions(lk.partners)} />
        <MultiSelect label="Engagement manager" allLabel="All managers" value={filters.managerIds} onChange={set('managerIds')}
          options={personOptions(lk.managers)} />
        <MultiSelect label="Client" allLabel="All clients" value={filters.clientIds} onChange={set('clientIds')}
          options={lk.clients.map((c) => ({ value: String(c.id), label: c.name }))} />
        <MultiSelect label="Status" allLabel="All statuses" value={filters.statuses} onChange={set('statuses')} options={STATUS_OPTIONS} />
        <MultiSelect label="Type" allLabel="All types" value={filters.sources} onChange={set('sources')} options={TYPE_OPTIONS} />
        <label className="check inline">
          <input type="checkbox" checked={overdue} onChange={(e) => {
            const next = new URLSearchParams(search);
            if (e.target.checked) next.set('overdue', '1'); else next.delete('overdue');
            setSearch(next);
          }} /> Overdue only
        </label>
      </FilterBar>

      <ErrorBox error={q.error} />
      {q.isLoading ? <Loading /> : items.length === 0 ? <Empty title="No action items match these filters" /> : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr><th>Action item</th><th className="col-progress">Progress</th><th>Client</th><th>Engagement manager</th><th>WBS-L2</th><th>Due</th><th>Type</th><th>Status</th><th aria-label="Edit" /></tr>
            </thead>
            <tbody>
              {items.map((a) => (
                <tr key={`${a.isGeneral ? 'g' : 'p'}${a.actionItemId}`} className={a.isOverdue ? 'row-overdue' : ''}>
                  <td>
                    {a.priority === 'High' && <span className="prio" title="High priority">!</span>}
                    {a.title}
                    {a.description && <div className="sub">{a.description}</div>}
                  </td>
                  <td className="col-progress"><ProgressCell item={a} /></td>
                  <td>{a.clientName}</td>
                  <td>{a.managerName}</td>
                  <td>{a.isGeneral ? <span className="muted">General</span> : <Link className="wbs" to={`/projects/${a.projectId}`}>{a.wbsL2}</Link>}</td>
                  <td><DueCell item={a} /></td>
                  <td><span className={`src src-${a.source}`}>{a.source === 'Manual' ? 'One-off' : a.source}</span></td>
                  <td><ActionStatusSelect item={a} /></td>
                  <td className="row-actions"><button className="btn btn-small btn-ghost" onClick={() => setEditing(a)}>Edit</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <p className="muted small">{items.length} item(s)</p>

      {adding && <ActionItemModal onClose={() => setAdding(false)} />}
      {editing && <ActionItemModal item={editing} onClose={() => setEditing(null)} />}
    </div>
  );
}
