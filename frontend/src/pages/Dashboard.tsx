import { Link } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api } from '../api';
import { fmtAmount, fmtDate, monthLabel } from '../format';
import { useCurrentMonth } from '../hooks';
import { Empty, ErrorBox, InvoicePill, Loading, useLookups, usePersistentState } from '../components/ui';
import { ActionStatusSelect } from '../components/forms';
import { ProgressCell } from '../components/Progress';

export default function DashboardPage() {
  const month = useCurrentMonth();
  const lk = useLookups();
  const [partnerId, setPartnerId] = usePersistentState<string>('dash-partner', '');
  const q = useQuery({
    queryKey: ['dashboard', month, partnerId],
    queryFn: () => api.dashboard({ month, partnerId: partnerId || undefined }),
  });
  const d = q.data;

  const totalInvoices = d ? d.invoicesRaised + d.invoicesOutstanding + d.invoicesNotRequired : 0;
  const raisedPct = d && totalInvoices > 0 ? Math.round((d.invoicesRaised / totalInvoices) * 100) : 0;

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>{monthLabel(month)}</h1>
          <p className="lede">Where invoicing and follow-ups stand this month.</p>
        </div>
        <div className="head-actions">
          <select className="input" value={partnerId} onChange={(e) => setPartnerId(e.target.value)} aria-label="Partner">
            <option value="">All partners</option>
            {lk.partners.map((p) => <option key={p.personId} value={p.personId}>{p.fullName}</option>)}
          </select>
        </div>
      </header>

      <ErrorBox error={q.error} />
      {q.isLoading || !d ? <Loading /> : (
        <>
          {/* The one bold element on this page: invoicing progress for the month */}
          <section className="progress-card" aria-label="Invoicing progress">
            <div className="progress-text">
              <p className="progress-big"><span className="num-text">{d.invoicesRaised}</span> of {totalInvoices} invoices raised</p>
              <p className="muted">
                {d.invoicesOutstanding > 0
                  ? `${d.invoicesOutstanding} still to raise for direct-billed projects. `
                  : 'Every direct-billed invoice is settled for this month. '}
                {d.centralProjects > 0 && `${d.centralProjects} project(s) are invoiced centrally and not counted.`}
              </p>
            </div>
            <div className="progress-bar" role="img" aria-label={`${raisedPct}% raised`}>
              <span className="seg seg-raised" style={{ width: `${totalInvoices ? (d.invoicesRaised / totalInvoices) * 100 : 0}%` }} />
              <span className="seg seg-pending" style={{ width: `${totalInvoices ? (d.invoicesOutstanding / totalInvoices) * 100 : 0}%` }} />
              <span className="seg seg-na" style={{ width: `${totalInvoices ? (d.invoicesNotRequired / totalInvoices) * 100 : 0}%` }} />
            </div>
            <dl className="progress-legend">
              <div><dt><i className="dot dot-raised" />Raised</dt><dd>{d.invoicesRaised}{d.raisedAmount > 0 && <span className="muted"> · {fmtAmount(d.raisedAmount)}</span>}</dd></div>
              <div><dt><i className="dot dot-pending" />To raise</dt><dd>{d.invoicesOutstanding}</dd></div>
              <div><dt><i className="dot dot-na" />Not required</dt><dd>{d.invoicesNotRequired}</dd></div>
            </dl>
          </section>

          <div className="stat-row">
            <Link to="/projects" className="stat"><span className="stat-n">{d.activeProjects}</span><span>active projects ({d.directProjects} direct, {d.centralProjects} central)</span></Link>
            <Link to="/actions" className="stat"><span className="stat-n">{d.openActionItems}</span><span>open action items</span></Link>
            <Link to="/actions?overdue=1" className={`stat ${d.overdueActionItems ? 'stat-alert' : ''}`}><span className="stat-n">{d.overdueActionItems}</span><span>overdue</span></Link>
          </div>

          <div className="two-col">
            <section className="panel">
              <header className="panel-head">
                <h2>Invoices to chase</h2>
                <Link to="/tracker" className="link">Open tracker</Link>
              </header>
              {d.outstandingInvoices.length === 0 ? <Empty title="Nothing pending for this month" /> : (
                <ul className="list">
                  {d.outstandingInvoices.map((r) => (
                    <li key={r.projectId} className="list-row">
                      <div>
                        <Link className="wbs" to={`/projects/${r.projectId}`}>{r.wbsL2}</Link>
                        <div className="sub">{r.clientName} · {r.managerName}</div>
                      </div>
                      <InvoicePill status={r.invoice?.status} />
                    </li>
                  ))}
                </ul>
              )}
            </section>

            <section className="panel">
              <header className="panel-head">
                <h2>By engagement manager</h2>
                <Link to="/follow-up" className="link">Follow-up list</Link>
              </header>
              {d.managers.length === 0 ? <Empty title="No managers yet" /> : (
                <table className="table table-compact">
                  <thead><tr><th>Manager</th><th className="num">Projects</th><th className="num">Invoices</th><th className="num">Open</th><th className="num">Overdue</th></tr></thead>
                  <tbody>
                    {d.managers.map((m) => (
                      <tr key={m.managerId}>
                        <td><Link to={`/follow-up?manager=${m.managerId}`}>{m.managerName}</Link></td>
                        <td className="num">{m.activeProjects}</td>
                        <td className="num">{m.outstandingInvoices || <span className="muted">0</span>}</td>
                        <td className="num">{m.openActionItems || <span className="muted">0</span>}</td>
                        <td className={`num ${m.overdueActionItems ? 'text-overdue' : ''}`}>{m.overdueActionItems || <span className="muted">0</span>}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </section>
          </div>

          <section className="panel">
            <header className="panel-head"><h2>Overdue action items</h2></header>
            {d.overdueItems.length === 0 ? <Empty title="No overdue items" /> : (
              <table className="table table-compact">
                <thead><tr><th>Action item</th><th className="col-progress">Progress</th><th>Client</th><th>Manager</th><th>Due</th><th>Status</th></tr></thead>
                <tbody>
                  {d.overdueItems.map((a) => (
                    <tr key={`${a.isGeneral ? 'g' : 'p'}${a.actionItemId}`}>
                      <td>{a.title}<div className="sub">{a.isGeneral ? 'General' : <Link to={`/projects/${a.projectId}`}>{a.wbsL2}</Link>}</div></td>
                      <td className="col-progress"><ProgressCell item={a} /></td>
                      <td>{a.clientName}</td>
                      <td>{a.managerName}</td>
                      <td className="text-overdue">{fmtDate(a.dueDate)}</td>
                      <td><ActionStatusSelect item={a} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </section>
        </>
      )}
    </div>
  );
}
