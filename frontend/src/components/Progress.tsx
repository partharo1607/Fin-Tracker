import { useState, type KeyboardEvent } from 'react';
import { useMutation, useQuery } from '@tanstack/react-query';
import { api } from '../api';
import { fmtDate, todayIso } from '../format';
import type { ActionItem } from '../types';
import { ErrorBox, Modal, useToast } from './ui';
import { useInvalidateAll } from './forms';

/**
 * Progress column for an action item: shows the latest dated update,
 * lets you type a new one inline, and opens the full history.
 */
export function ProgressCell({ item, compact }: { item: ActionItem; compact?: boolean }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const [editing, setEditing] = useState(false);
  const [text, setText] = useState('');
  const [history, setHistory] = useState(false);

  const add = useMutation({
    mutationFn: () => api.addActionUpdate(item.actionItemId, { updateDate: null, updateText: text.trim() }, item.isGeneral),
    onSuccess: () => { toast('Update saved'); setText(''); setEditing(false); invalidate(); },
    onError: (e) => toast((e as Error).message, 'err'),
  });

  const onKey = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); if (text.trim()) add.mutate(); }
    if (e.key === 'Escape') { e.stopPropagation(); setEditing(false); setText(''); }
  };

  return (
    <div className={`progress-cell ${compact ? 'is-compact' : ''}`}>
      {item.latestUpdate && (
        <p className="progress-latest">
          <time>{fmtDate(item.latestUpdateDate)}</time> {item.latestUpdate}
        </p>
      )}

      {editing ? (
        <div className="progress-edit">
          <textarea className="input input-compact" rows={2} autoFocus value={text}
            placeholder="What's the latest? Enter to save, Shift+Enter for a new line"
            onChange={(e) => setText(e.target.value)} onKeyDown={onKey}
            aria-label={`Progress update for ${item.title}`} />
          <div className="progress-edit-actions">
            <button className="btn btn-small btn-primary" disabled={!text.trim() || add.isPending} onClick={() => add.mutate()}>
              Save update
            </button>
            <button className="btn btn-small btn-ghost" onClick={() => { setEditing(false); setText(''); }}>Cancel</button>
          </div>
        </div>
      ) : (
        <div className="progress-links">
          <button className="link-btn small" onClick={() => setEditing(true)}>
            {item.latestUpdate ? 'Add update' : '+ Add progress'}
          </button>
          {item.updateCount > 1 && (
            <button className="link-btn small muted-link" onClick={() => setHistory(true)}>History ({item.updateCount})</button>
          )}
          {item.updateCount === 1 && (
            <button className="link-btn small muted-link" onClick={() => setHistory(true)}>Edit</button>
          )}
        </div>
      )}

      {history && <ProgressHistoryModal item={item} onClose={() => setHistory(false)} />}
    </div>
  );
}

/** Full progress history for one action item, with add (any date) and delete. */
export function ProgressHistoryModal({ item, onClose }: { item: ActionItem; onClose: () => void }) {
  const toast = useToast();
  const invalidate = useInvalidateAll();
  const q = useQuery({ queryKey: ['action-items', 'updates', item.isGeneral, item.actionItemId], queryFn: () => api.actionUpdates(item.actionItemId, item.isGeneral) });
  const [text, setText] = useState('');
  const [date, setDate] = useState(todayIso());

  const add = useMutation({
    mutationFn: () => api.addActionUpdate(item.actionItemId, { updateDate: date, updateText: text.trim() }, item.isGeneral),
    onSuccess: () => { toast('Update saved'); setText(''); invalidate(); q.refetch(); },
  });
  const del = useMutation({
    mutationFn: (updateId: number) => api.deleteActionUpdate(updateId, item.isGeneral),
    onSuccess: () => { invalidate(); q.refetch(); },
    onError: (e) => toast((e as Error).message, 'err'),
  });

  return (
    <Modal title="Progress history" onClose={onClose} footer={<button className="btn" onClick={onClose}>Close</button>}>
      <div className="project-context">
        <strong>{item.title}</strong>
        <div className="sub">{item.isGeneral ? `General · ${item.managerName}` : `${item.wbsL2} · ${item.clientName} · ${item.managerName}`}</div>
      </div>

      <form className="note-form" onSubmit={(e) => { e.preventDefault(); if (text.trim()) add.mutate(); }}>
        <textarea className="input" rows={2} value={text} onChange={(e) => setText(e.target.value)}
          placeholder="New progress update" aria-label="New progress update" />
        <div className="note-form-row">
          <input className="input input-compact" type="date" value={date} onChange={(e) => setDate(e.target.value)} aria-label="Update date" />
          <button className="btn btn-small btn-primary" disabled={!text.trim() || add.isPending}>Save update</button>
        </div>
      </form>
      <ErrorBox error={add.error} />

      {q.isLoading ? <p className="muted small">Loading…</p> : (q.data ?? []).length === 0 ? <p className="muted small">No updates yet.</p> : (
        <ol className="timeline">
          {(q.data ?? []).map((u) => (
            <li key={u.updateId}>
              <time>{fmtDate(u.updateDate)}</time>
              <p>{u.updateText}</p>
              <button className="link-btn small" onClick={() => confirm('Delete this update?') && del.mutate(u.updateId)}>Delete</button>
            </li>
          ))}
        </ol>
      )}
    </Modal>
  );
}
