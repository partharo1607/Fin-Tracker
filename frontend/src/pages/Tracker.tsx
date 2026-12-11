import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api, downloads } from '../api';
import { fmtAmount, fmtDate, invoiceLabel, monthLabel, todayIso } from '../format';
import { toParams, useCurrentMonth } from '../hooks';
import type { InvoiceStatus, TrackerRow } from '../types';
import MonthStrip from '../components/MonthStrip';
import { CentralBadge, Empty, ErrorBox, FilterBar, InvoicePill, Loading, usePersistentState, useToast, type Filters } from '../components/ui';
import { InvoiceModal, ProjectModal, useInvalidateAll } from '../components/forms';

type View = 'all' | 'outstanding' | 'raised' | 'central';
const OUTSTANDING: InvoiceStatus[] = ['Pending', 'ToBeRaised', 'OnHold'];

export default function TrackerPage() {
  const current = useCurrentMonth();
  const [month, setMonth] = useState<string | null>(null);
  const m = month ?? current;
  const [filters, setFilters] = usePersistentState<Filters>('tracker-filters', {});
  const [view, setView] = useState<View>('all');
  const [editing, setEditing] = useState<TrackerRow | null>(null);
  const [adding, setAdding] = useState(false);
  const [selected, setSelected] = useState<number[]>([]);
  const toast = useToast();
  const invalidate = useInvalidateAll();

  const q = useQuery({
    queryKey: ['tracker', m, filters],
    queryFn: () => api.tracker({ month: m, ...toParams(filters as Record<string, string | undefined>) }),
  });
  const rows = q.data ?? [];

  const counts = useMemo(() => ({
    all: rows.length,
    outstanding: rows.filter((r) => r.invoice && OUTSTANDING.includes(r.invoice.status)).length,
    raised: rows.filter((r) => r.invoice?.status === 'Raised').length,
    central: rows.filter((r) => r.billingType === 'Central').length,
  }), [rows]);

  const visible = rows.filter((r) =>
    view === 'all' ? true
      : view === 'central' ? r.billingType === 'Central'
        : view === 'raised' ? r.invoice?.status === 'Raised'
          : !!r.invoice && OUTSTANDING.includes(r.invoice.status));

  const quick = useMutation({
    mutationFn: ({ ids, status }: { ids: number[]; status: InvoiceStatus }) => api.bulkInvoices(ids, status, null),
    onSuccess: (res, v) => {
      toast(`${res.updated} invoice(s) marked ${invoiceLabel[v.status].toLowerCase()}`);
      setSelected([]);
      invalidate();
    },
    onError: (e) => toast((e as Error).message, 'err'),
  });

  const selectable = visible.filter((r) => r.invoice).map((r) => r.invoice!.invoiceTrackingId);
  const allSelected = selectable.length > 0 && selectable.every((id) => selected.includes(id));
  const toggle = (id: number) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Monthly tracker</h1>
          <p className="lede">Invoice status for every active WBS-L2 in {monthLabel(m)}.</p>
        </div>
        <div className="head-actions">
          <a className="btn" href={downloads.tracker({ month: m, ...toParams(filters as Record<string, string | undefined>) })}>
            Download tracker (Excel)
          </a>
          <button className="btn btn-primary" onClick={() => setAdding(true)}>Add project</button>
        </div>
      </header>

      <MonthStrip value={m} current={current} onChange={(v) => { setMonth(v); setSelected([]); }} />

      <FilterBar value={filters} onChange={setFilters}>
        <div className="segmented" role="tablist" aria-label="Show">
          {([
            ['all', 'All'], ['outstanding', 'To chase'], ['raised', 'Raised'], ['central', 'Central'],
          ] as [View, string][]).map(([k, label]) => (
            <button key={k} role="tab" aria-selected={view === k} className={view === k ? 'is-on' : ''} onClick={() => setView(k)}>
              {label} <span className="count">{counts[k]}</span>
            </button>
          ))}
        </div>
      </FilterBar>

      {selected.length > 0 && (
        <div className="bulk-bar">
          <span>{selected.length} selected</span>
          <button className="btn btn-small btn-raised" onClick={() => quick.mutate({ ids: selected, status: 'Raised' })}>Mark raised</button>
          <button className="btn btn-small" onClick={() => quick.mutate({ ids: selected, status: 'Pending' })}>Mark pending</button>
          <button className="btn btn-small" onClick={() => quick.mutate({ ids: selected, status: 'NotRequired' })}>Not required</button>
          <button className="btn btn-ghost btn-small" onClick={() => setSelected([])}>Clear</button>
        </div>
      )}

      <ErrorBox error={q.error} />
      {q.isLoading ? <Loading /> : visible.length === 0 ? (
        <Empty title={rows.length === 0 ? 'No active projects yet' : 'Nothing in this view'}>
          {rows.length === 0 && <p>Add a project, or import your existing Excel from <Link to="/excel">Import &amp; export</Link>.</p>}
        </Empty>
      ) : (
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th className="col-check">
                  <input type="checkbox" aria-label="Select all" checked={allSelected}
                    onChange={() => setSelected(allSelected ? [] : selectable)} />
                </th>
                <th>WBS-L2</th>
                <th>Client</th>
                <th>Engagement manager</th>
                <th>Invoice</th>
                <th>Invoice details</th>
                <th className="num">Open items</th>
                <th>Latest note</th>
                <th aria-label="Actions" />
              </tr>
            </thead>
            <tbody>
              {visible.map((r) => {
                const inv = r.invoice;
                const outstanding = inv && OUTSTANDING.includes(inv.status);
                return (
                  <tr key={r.projectId} className={r.billingType === 'Central' ? 'row-central' : ''}>
                    <td className="col-check">
                      {inv && <input type="checkbox" aria-label={`Select ${r.wbsL2}`}
                        checked={selected.includes(inv.invoiceTrackingId)} onChange={() => toggle(inv.invoiceTrackingId)} />}
                    </td>
                    <td>
                      <Link className="wbs" to={`/projects/${r.projectId}`}>{r.wbsL2}</Link>
                      {r.wbsDescription && <div className="sub">{r.wbsDescription}</div>}
                    </td>
                    <td>{r.clientName}</td>
                    <td>{r.managerName}</td>
                    <td>
                      {r.billingType === 'Central' ? <CentralBadge /> : inv ? (
                        <button className="pill-btn" onClick={() => setEditing(r)} title="Update invoice status">
                          <InvoicePill status={inv.status} />
                        </button>
                      ) : <span className="muted small">Starts after this month</span>}
                    </td>
                    <td className="small">
                      {inv && (inv.invoiceNumber || inv.invoiceAmount || inv.invoiceDate) ? (
                        <>
                          {inv.invoiceNumber && <div>#{inv.invoiceNumber}</div>}
                          {inv.invoiceAmount != null && <div className="num-text">{fmtAmount(inv.invoiceAmount)}</div>}
                          {inv.invoiceDate && <div className="muted">{fmtDate(inv.invoiceDate)}</div>}
                        </>
                      ) : inv?.remarks ? <span className="muted">{inv.remarks}</span> : null}
                    </td>
                    <td className="num">
                      {r.openActionItems > 0
                        ? <Link to={`/projects/${r.projectId}`} className="count-link">{r.openActionItems}</Link>
                        : <span className="muted">0</span>}
                    </td>
                    <td className="note-cell">
                      {r.latestNote && <><span className="muted small">{fmtDate(r.latestNoteDate)}</span> {r.latestNote}</>}
                    </td>
                    <td className="row-actions">
                      {outstanding && (
                        <button className="btn btn-small btn-raised" disabled={quick.isPending}
                          onClick={() => quick.mutate({ ids: [inv!.invoiceTrackingId], status: 'Raised' })}
                          title={`Mark raised today (${fmtDate(todayIso())})`}>Raised</button>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}

      {editing?.invoice && (
        <InvoiceModal invoice={editing.invoice} title={`${editing.wbsL2} · ${editing.clientName}`} onClose={() => setEditing(null)} />
      )}
      {adding && <ProjectModal onClose={() => setAdding(false)} />}
    </div>
  );
}
