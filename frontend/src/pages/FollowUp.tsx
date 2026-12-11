import { useMemo } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { api, downloads } from '../api';
import { fmtDate } from '../format';
import type { ActionItem } from '../types';
import { Empty, ErrorBox, Loading, useLookups, useToast } from '../components/ui';
import { ActionStatusSelect } from '../components/forms';
import { ProgressCell } from '../components/Progress';

/** Pending items grouped by engagement manager, with a ready-to-send follow-up message. */
export default function FollowUpPage() {
  const [search, setSearch] = useSearchParams();
  const managerId = search.get('manager') ?? '';
  const lk = useLookups();
  const toast = useToast();

  const q = useQuery({
    queryKey: ['action-items', 'follow-up', managerId],
    queryFn: () => api.actionItems({ managerId: managerId || undefined }),
  });

  const groups = useMemo(() => {
    const byMgr = new Map<number, { name: string; items: ActionItem[] }>();
    for (const a of q.data ?? []) {
      const g = byMgr.get(a.managerId) ?? { name: a.managerName, items: [] };
      g.items.push(a);
      byMgr.set(a.managerId, g);
    }
    return [...byMgr.entries()]
      .map(([id, g]) => ({ id, ...g, overdue: g.items.filter((i) => i.isOverdue).length }))
      .sort((a, b) => b.overdue - a.overdue || b.items.length - a.items.length || a.name.localeCompare(b.name));
  }, [q.data]);

  const emailOf = (id: number) => lk.managers.find((m) => m.personId === id)?.email ?? '';

  const message = (name: string, items: ActionItem[]) => {
    const byClient = new Map<string, ActionItem[]>();
    for (const i of items) byClient.set(i.clientName, [...(byClient.get(i.clientName) ?? []), i]);
    const lines = [...byClient.entries()].flatMap(([client, list]) => [
      `${client}`,
      ...list.map((i) => `  - ${i.title} (${i.isGeneral ? 'General' : i.wbsL2}${i.dueDate ? `, due ${fmtDate(i.dueDate)}` : ''})`
        + (i.latestUpdate ? `\n      Last update ${fmtDate(i.latestUpdateDate)}: ${i.latestUpdate}` : '')),
    ]);
    return `Hi ${name.split(' ')[0]},\n\nCould you help me with an update on the following?\n\n${lines.join('\n')}\n\nThanks`;
  };

  const copy = async (text: string) => {
    try { await navigator.clipboard.writeText(text); toast('Follow-up copied'); }
    catch { toast('Could not copy. Select the text and copy it manually.', 'err'); }
  };

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Manager follow-up</h1>
          <p className="lede">Everything pending, grouped by the engagement manager to chase.</p>
        </div>
        <div className="head-actions">
          <select className="input" value={managerId} aria-label="Engagement manager"
            onChange={(e) => { const n = new URLSearchParams(search); if (e.target.value) n.set('manager', e.target.value); else n.delete('manager'); setSearch(n); }}>
            <option value="">All managers</option>
            {lk.managers.map((m) => <option key={m.personId} value={m.personId}>{m.fullName}</option>)}
          </select>
          <a className="btn" href={downloads.actionItems({ managerId: managerId || undefined })}>Download (Excel)</a>
        </div>
      </header>

      <ErrorBox error={q.error} />
      {q.isLoading ? <Loading /> : groups.length === 0 ? <Empty title="Nothing to chase right now" /> : (
        <div className="followups">
          {groups.map((g) => {
            const text = message(g.name, g.items);
            const email = emailOf(g.id);
            return (
              <section key={g.id} className="panel followup">
                <header className="panel-head">
                  <div>
                    <h2>{g.name}</h2>
                    <p className="sub">
                      {g.items.length} pending{g.overdue > 0 && <span className="text-overdue"> · {g.overdue} overdue</span>}
                      {email && <> · {email}</>}
                    </p>
                  </div>
                  <div className="head-actions">
                    <button className="btn btn-small" onClick={() => copy(text)}>Copy follow-up</button>
                    {email && (
                      <a className="btn btn-small" href={`mailto:${email}?subject=${encodeURIComponent('Pending items – update needed')}&body=${encodeURIComponent(text)}`}>
                        Email
                      </a>
                    )}
                  </div>
                </header>
                <table className="table table-compact">
                  <thead><tr><th>Action item</th><th className="col-progress">Progress</th><th>Client</th><th>WBS-L2</th><th>Due</th><th>Status</th></tr></thead>
                  <tbody>
                    {g.items.map((a) => (
                      <tr key={`${a.isGeneral ? 'g' : 'p'}${a.actionItemId}`} className={a.isOverdue ? 'row-overdue' : ''}>
                        <td>{a.title}</td>
                        <td className="col-progress"><ProgressCell item={a} /></td>
                        <td>{a.clientName}</td>
                        <td>{a.isGeneral ? <span className="muted">General</span> : <Link className="wbs" to={`/projects/${a.projectId}`}>{a.wbsL2}</Link>}</td>
                        <td className={a.isOverdue ? 'text-overdue' : ''}>{fmtDate(a.dueDate) || '—'}</td>
                        <td><ActionStatusSelect item={a} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </section>
            );
          })}
        </div>
      )}
    </div>
  );
}
