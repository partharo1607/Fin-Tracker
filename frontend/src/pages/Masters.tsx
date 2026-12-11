import { useState } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '../api';
import type { Named, Person, Role } from '../types';
import { Empty, ErrorBox, Loading, useToast } from '../components/ui';
import { useInvalidateAll } from '../components/forms';

type Tab = 'people' | 'clients' | 'areas';

export default function MastersPage() {
  const [tab, setTab] = useState<Tab>('people');
  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>People &amp; clients</h1>
          <p className="lede">The names used across projects. Add an email for managers to enable one-click follow-up emails.</p>
        </div>
      </header>
      <div className="segmented" role="tablist">
        <button role="tab" aria-selected={tab === 'people'} className={tab === 'people' ? 'is-on' : ''} onClick={() => setTab('people')}>People</button>
        <button role="tab" aria-selected={tab === 'clients'} className={tab === 'clients' ? 'is-on' : ''} onClick={() => setTab('clients')}>Clients</button>
        <button role="tab" aria-selected={tab === 'areas'} className={tab === 'areas' ? 'is-on' : ''} onClick={() => setTab('areas')}>Service areas</button>
      </div>
      {tab === 'people' && <PeopleTab />}
      {tab === 'clients' && <NamedTab kind="clients" />}
      {tab === 'areas' && <NamedTab kind="areas" />}
    </div>
  );
}

// ---------------------------------------------------------------- people
const ROLES: Role[] = ['Partner', 'Director', 'Manager'];

function PeopleTab() {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const q = useQuery({ queryKey: ['people'], queryFn: () => api.people({ includeInactive: true }) });
  const [draft, setDraft] = useState({ fullName: '', email: '', role: 'Manager' as Role });
  const [edit, setEdit] = useState<Person | null>(null);

  const create = useMutation({
    mutationFn: () => api.createPerson({ fullName: draft.fullName, email: draft.email || null, role: draft.role, isActive: true }),
    onSuccess: (p) => { toast(`${p.fullName} added`); setDraft({ ...draft, fullName: '', email: '' }); invalidate(); },
  });
  const update = useMutation({
    mutationFn: (p: Person) => api.updatePerson(p.personId, { fullName: p.fullName, email: p.email || null, role: p.role, isActive: p.isActive }),
    onSuccess: () => { toast('Saved'); setEdit(null); invalidate(); },
  });
  const remove = useMutation({
    mutationFn: api.deletePerson,
    onSuccess: () => { toast('Deleted'); invalidate(); },
    onError: (e) => toast((e as Error).message, 'err'),
  });

  return (
    <section className="panel">
      <form className="inline-form" onSubmit={(e) => { e.preventDefault(); create.mutate(); }}>
        <input className="input" placeholder="Full name" value={draft.fullName} onChange={(e) => setDraft({ ...draft, fullName: e.target.value })} required aria-label="Full name" />
        <input className="input" type="email" placeholder="Email (optional)" value={draft.email} onChange={(e) => setDraft({ ...draft, email: e.target.value })} aria-label="Email" />
        <select className="input" value={draft.role} onChange={(e) => setDraft({ ...draft, role: e.target.value as Role })} aria-label="Role">
          {ROLES.map((r) => <option key={r}>{r}</option>)}
        </select>
        <button className="btn btn-primary" disabled={create.isPending}>Add person</button>
      </form>
      <ErrorBox error={create.error || update.error} />
      {q.isLoading ? <Loading /> : (q.data ?? []).length === 0 ? <Empty title="No people yet" /> : (
        <table className="table table-compact">
          <thead><tr><th>Name</th><th>Email</th><th>Role</th><th>Active</th><th aria-label="Actions" /></tr></thead>
          <tbody>
            {(q.data ?? []).map((p) => edit?.personId === p.personId ? (
              <tr key={p.personId} className="row-editing">
                <td><input className="input input-compact" value={edit.fullName} onChange={(e) => setEdit({ ...edit, fullName: e.target.value })} aria-label="Name" /></td>
                <td><input className="input input-compact" value={edit.email ?? ''} onChange={(e) => setEdit({ ...edit, email: e.target.value })} aria-label="Email" /></td>
                <td>
                  <select className="input input-compact" value={edit.role} onChange={(e) => setEdit({ ...edit, role: e.target.value as Role })} aria-label="Role">
                    {ROLES.map((r) => <option key={r}>{r}</option>)}
                  </select>
                </td>
                <td><input type="checkbox" checked={edit.isActive} onChange={(e) => setEdit({ ...edit, isActive: e.target.checked })} aria-label="Active" /></td>
                <td className="row-actions">
                  <button className="btn btn-small btn-primary" onClick={() => update.mutate(edit)}>Save</button>
                  <button className="btn btn-small btn-ghost" onClick={() => setEdit(null)}>Cancel</button>
                </td>
              </tr>
            ) : (
              <tr key={p.personId} className={p.isActive ? '' : 'row-closed'}>
                <td>{p.fullName}</td>
                <td>{p.email ?? <span className="muted">—</span>}</td>
                <td>{p.role}</td>
                <td>{p.isActive ? 'Yes' : 'No'}</td>
                <td className="row-actions">
                  <button className="btn btn-small btn-ghost" onClick={() => setEdit(p)}>Edit</button>
                  <button className="btn btn-small btn-ghost" onClick={() => confirm(`Delete ${p.fullName}?`) && remove.mutate(p.personId)}>Delete</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}

// ---------------------------------------------------------------- clients / service areas
function NamedTab({ kind }: { kind: 'clients' | 'areas' }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const isClients = kind === 'clients';
  const noun = isClients ? 'client' : 'service area';
  const q = useQuery({
    queryKey: [isClients ? 'clients' : 'service-areas'],
    queryFn: () => (isClients ? api.clients({ includeInactive: true }) : api.serviceAreas({ includeInactive: true })),
  });
  const [name, setName] = useState('');
  const [edit, setEdit] = useState<Named | null>(null);

  const create = useMutation({
    mutationFn: () => (isClients ? api.createClient : api.createServiceArea)({ name, isActive: true }),
    onSuccess: () => { toast(`${name} added`); setName(''); invalidate(); },
  });
  const update = useMutation({
    mutationFn: (n: Named) => (isClients ? api.updateClient : api.updateServiceArea)(n.id, { name: n.name, isActive: n.isActive }),
    onSuccess: () => { toast('Saved'); setEdit(null); invalidate(); },
  });
  const remove = useMutation({
    mutationFn: (id: number) => (isClients ? api.deleteClient : api.deleteServiceArea)(id),
    onSuccess: () => { toast('Deleted'); invalidate(); },
    onError: (e) => toast((e as Error).message, 'err'),
  });

  return (
    <section className="panel">
      <form className="inline-form" onSubmit={(e) => { e.preventDefault(); create.mutate(); }}>
        <input className="input" placeholder={`New ${noun} name`} value={name} onChange={(e) => setName(e.target.value)} required aria-label="Name" />
        <button className="btn btn-primary" disabled={create.isPending}>Add {noun}</button>
      </form>
      <ErrorBox error={create.error || update.error} />
      {q.isLoading ? <Loading /> : (q.data ?? []).length === 0 ? <Empty title={`No ${noun}s yet`} /> : (
        <table className="table table-compact">
          <thead><tr><th>Name</th><th>Active</th><th aria-label="Actions" /></tr></thead>
          <tbody>
            {(q.data ?? []).map((n) => edit?.id === n.id ? (
              <tr key={n.id} className="row-editing">
                <td><input className="input input-compact" value={edit.name} onChange={(e) => setEdit({ ...edit, name: e.target.value })} aria-label="Name" /></td>
                <td><input type="checkbox" checked={edit.isActive} onChange={(e) => setEdit({ ...edit, isActive: e.target.checked })} aria-label="Active" /></td>
                <td className="row-actions">
                  <button className="btn btn-small btn-primary" onClick={() => update.mutate(edit)}>Save</button>
                  <button className="btn btn-small btn-ghost" onClick={() => setEdit(null)}>Cancel</button>
                </td>
              </tr>
            ) : (
              <tr key={n.id} className={n.isActive ? '' : 'row-closed'}>
                <td>{n.name}</td>
                <td>{n.isActive ? 'Yes' : 'No'}</td>
                <td className="row-actions">
                  <button className="btn btn-small btn-ghost" onClick={() => setEdit(n)}>Edit</button>
                  <button className="btn btn-small btn-ghost" onClick={() => confirm(`Delete ${n.name}?`) && remove.mutate(n.id)}>Delete</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}
