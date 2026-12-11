import { useRef, useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { api, downloads } from '../api';
import { useCurrentMonth } from '../hooks';
import { ErrorBox, useLookups } from '../components/ui';
import { useInvalidateAll } from '../components/forms';

export default function ImportExportPage() {
  const current = useCurrentMonth();
  const lk = useLookups();
  const invalidate = useInvalidateAll();
  const fileRef = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File | null>(null);
  const [month, setMonth] = useState<string>('');
  const [partnerId, setPartnerId] = useState('');
  const [includeClosed, setIncludeClosed] = useState(false);
  const [managerId, setManagerId] = useState('');
  const [actionStatus, setActionStatus] = useState('pending');

  const imp = useMutation({
    mutationFn: () => api.importExcel(file!),
    onSuccess: () => { invalidate(); setFile(null); if (fileRef.current) fileRef.current.value = ''; },
  });
  const r = imp.data;
  const m = month || current;

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Import &amp; export</h1>
          <p className="lede">Bring in your existing Excel tracker, and download it back in the same format.</p>
        </div>
      </header>

      <div className="two-col">
        <section className="panel">
          <header className="panel-head"><h2>Import your Excel tracker</h2></header>
          <p className="small">
            The first sheet needs these headers (order doesn’t matter): WBS-L2, Comments, Client Name,
            Engagement Participating Partner/Director/Manager Name, WBS-L2-Description, Service Area, Action Items.
          </p>
          <ul className="small bullets">
            <li>Existing WBS-L2s are updated, new ones are added.</li>
            <li>Comments are saved as a dated note, so your history is kept.</li>
            <li>Each line in Action Items becomes an open action item.</li>
            <li>Rows whose comments mention “central” are set as invoiced centrally. You can change this on the project.</li>
          </ul>
          <form className="upload" onSubmit={(e) => { e.preventDefault(); if (file) imp.mutate(); }}>
            <input ref={fileRef} type="file" accept=".xlsx,.xlsm" className="input"
              onChange={(e) => setFile(e.target.files?.[0] ?? null)} aria-label="Excel file" />
            <button className="btn btn-primary" disabled={!file || imp.isPending}>{imp.isPending ? 'Importing…' : 'Import file'}</button>
          </form>
          <a className="link small" href={downloads.template()}>Download a blank template</a>
          <ErrorBox error={imp.error} />
          {r && (
            <div className="import-result">
              <p><strong>{r.rowsRead}</strong> rows read: {r.projectsCreated} projects added, {r.projectsUpdated} updated,
                {' '}{r.notesAdded} notes and {r.actionItemsAdded} action items added.</p>
              {r.errors.length > 0 && (
                <>
                  <p className="text-overdue">{r.errors.length} row(s) need attention:</p>
                  <ul className="small bullets">{r.errors.map((e, i) => <li key={i}>{e}</li>)}</ul>
                </>
              )}
            </div>
          )}
        </section>

        <div className="stack">
          <section className="panel">
            <header className="panel-head"><h2>Tracker in the original format</h2></header>
            <p className="small muted">Sno, WBS-L2, Comments, Client Name, Partner, Director, Manager, WBS-L2-Description, Service Area, Action Items. Comments show that month’s invoice status and the latest note.</p>
            <div className="form-grid">
              <label className="field"><span className="field-label">Month</span>
                <input className="input" type="month" value={m} max={current} onChange={(e) => setMonth(e.target.value)} />
              </label>
              <label className="field"><span className="field-label">Partner</span>
                <select className="input" value={partnerId} onChange={(e) => setPartnerId(e.target.value)}>
                  <option value="">All partners</option>
                  {lk.partners.map((p) => <option key={p.personId} value={p.personId}>{p.fullName}</option>)}
                </select>
              </label>
            </div>
            <label className="check"><input type="checkbox" checked={includeClosed} onChange={(e) => setIncludeClosed(e.target.checked)} /> Include closed projects</label>
            <a className="btn btn-primary" href={downloads.tracker({ month: m, partnerId: partnerId || undefined, status: includeClosed ? 'All' : undefined })}>
              Download tracker
            </a>
          </section>

          <section className="panel">
            <header className="panel-head"><h2>Action items</h2></header>
            <p className="small muted">Action Item, Client Name, Engagement Manager, plus WBS-L2, due date, status and type.</p>
            <div className="form-grid">
              <label className="field"><span className="field-label">Engagement manager</span>
                <select className="input" value={managerId} onChange={(e) => setManagerId(e.target.value)}>
                  <option value="">All managers</option>
                  {lk.managers.map((p) => <option key={p.personId} value={p.personId}>{p.fullName}</option>)}
                </select>
              </label>
              <label className="field"><span className="field-label">Which items</span>
                <select className="input" value={actionStatus} onChange={(e) => setActionStatus(e.target.value)}>
                  <option value="pending">Open and in progress</option>
                  <option value="Done">Done</option>
                  <option value="all">Everything</option>
                </select>
              </label>
            </div>
            <a className="btn btn-primary" href={downloads.actionItems({ managerId: managerId || undefined, status: actionStatus, partnerId: partnerId || undefined })}>
              Download action items
            </a>
          </section>
        </div>
      </div>
    </div>
  );
}
