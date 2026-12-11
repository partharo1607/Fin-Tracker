import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';
import { api } from '../api';
import { actionLabel, invoiceLabel } from '../format';
import type { ActionStatus, BillingType, InvoiceStatus } from '../types';

// ---------------------------------------------------------------- status pills
export function InvoicePill({ status }: { status: InvoiceStatus | null | undefined }) {
  if (!status) return <span className="pill pill-muted">No entry</span>;
  return <span className={`pill inv-${status}`}>{invoiceLabel[status]}</span>;
}

export function CentralBadge() {
  return <span className="pill pill-central" title="Invoiced centrally – no invoice to raise">Centrally invoiced</span>;
}

export function BillingCell({ billingType, status }: { billingType: BillingType; status: InvoiceStatus | null | undefined }) {
  return billingType === 'Central' ? <CentralBadge /> : <InvoicePill status={status} />;
}

export function ActionPill({ status, overdue }: { status: ActionStatus; overdue?: boolean }) {
  if (overdue) return <span className="pill act-overdue">Overdue</span>;
  return <span className={`pill act-${status}`}>{actionLabel[status]}</span>;
}

// ---------------------------------------------------------------- modal
export function Modal({ title, onClose, children, footer, wide }: {
  title: string; onClose: () => void; children: ReactNode; footer?: ReactNode; wide?: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    document.addEventListener('keydown', onKey);
    ref.current?.querySelector<HTMLElement>('input, select, textarea, button')?.focus();
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <div className="modal-backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className={`modal ${wide ? 'modal-wide' : ''}`} role="dialog" aria-modal="true" aria-label={title} ref={ref}>
        <header className="modal-head">
          <h2>{title}</h2>
          <button className="icon-btn" onClick={onClose} aria-label="Close">✕</button>
        </header>
        <div className="modal-body">{children}</div>
        {footer && <footer className="modal-foot">{footer}</footer>}
      </div>
    </div>
  );
}

export function Field({ label, children, hint, span }: { label: string; children: ReactNode; hint?: string; span?: boolean }) {
  return (
    <label className={`field ${span ? 'field-span' : ''}`}>
      <span className="field-label">{label}</span>
      {children}
      {hint && <span className="field-hint">{hint}</span>}
    </label>
  );
}

export function Empty({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="empty">
      <p className="empty-title">{title}</p>
      {children && <div className="empty-body">{children}</div>}
    </div>
  );
}

export function ErrorBox({ error }: { error: unknown }) {
  if (!error) return null;
  return <div className="error-box">{error instanceof Error ? error.message : String(error)}</div>;
}

export function Loading() {
  return <div className="loading">Loading…</div>;
}

// ---------------------------------------------------------------- toast
type Toast = { id: number; text: string; kind: 'ok' | 'err' };
const ToastCtx = createContext<(text: string, kind?: 'ok' | 'err') => void>(() => {});

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);
  const push = useCallback((text: string, kind: 'ok' | 'err' = 'ok') => {
    const id = Date.now() + Math.random();
    setToasts((t) => [...t, { id, text, kind }]);
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), kind === 'err' ? 6000 : 3000);
  }, []);
  return (
    <ToastCtx.Provider value={push}>
      {children}
      <div className="toasts" aria-live="polite">
        {toasts.map((t) => <div key={t.id} className={`toast toast-${t.kind}`}>{t.text}</div>)}
      </div>
    </ToastCtx.Provider>
  );
}
export const useToast = () => useContext(ToastCtx);

// ---------------------------------------------------------------- lookups
export function useLookups() {
  const people = useQuery({ queryKey: ['people'], queryFn: () => api.people({ includeInactive: true }) });
  const clients = useQuery({ queryKey: ['clients'], queryFn: () => api.clients({ includeInactive: true }) });
  const areas = useQuery({ queryKey: ['service-areas'], queryFn: () => api.serviceAreas({ includeInactive: true }) });
  const all = people.data ?? [];
  return {
    partners: all.filter((p) => p.role === 'Partner'),
    directors: all.filter((p) => p.role === 'Director'),
    managers: all.filter((p) => p.role === 'Manager'),
    clients: clients.data ?? [],
    serviceAreas: areas.data ?? [],
    loading: people.isLoading || clients.isLoading || areas.isLoading,
  };
}

// ---------------------------------------------------------------- filters
export interface Filters {
  partnerId?: string;
  managerId?: string;
  clientId?: string;
  search?: string;
}

export function FilterBar({ value, onChange, show = ['partner', 'manager', 'client', 'search'], twoRows = false, children }: {
  value: Filters;
  onChange: (f: Filters) => void;
  show?: ('partner' | 'manager' | 'client' | 'search')[];
  twoRows?: boolean;
  children?: ReactNode;
}) {
  const lk = useLookups();
  const set = (k: keyof Filters) => (e: { target: { value: string } }) => onChange({ ...value, [k]: e.target.value || undefined });
  return (
    <div className={`filter-bar ${twoRows ? 'filter-bar-2' : ''}`}>
      {show.includes('search') && (
        <input className="input search" type="search" placeholder="Search WBS, client or manager"
          value={value.search ?? ''} onChange={set('search')} aria-label="Search" />
      )}
      {show.includes('partner') && (
        <select className="input" value={value.partnerId ?? ''} onChange={set('partnerId')} aria-label="Partner">
          <option value="">All partners</option>
          {lk.partners.map((p) => <option key={p.personId} value={p.personId}>{p.fullName}</option>)}
        </select>
      )}
      {show.includes('manager') && (
        <select className="input" value={value.managerId ?? ''} onChange={set('managerId')} aria-label="Engagement manager">
          <option value="">All managers</option>
          {lk.managers.map((p) => <option key={p.personId} value={p.personId}>{p.fullName}</option>)}
        </select>
      )}
      {twoRows && <div className="filter-break" aria-hidden />}
      {show.includes('client') && (
        <select className="input" value={value.clientId ?? ''} onChange={set('clientId')} aria-label="Client">
          <option value="">All clients</option>
          {lk.clients.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
        </select>
      )}
      {children}
    </div>
  );
}

/**
 * Dropdown with a checkbox against every option. Ticking an option adds it to the filter straight away;
 * nothing ticked means "no filter" (the `allLabel` is shown).
 */
export function MultiSelect({ label, allLabel, options, value, onChange }: {
  label: string;
  allLabel: string;
  options: { value: string; label: string }[];
  value: string[];
  onChange: (v: string[]) => void;
}) {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const away = (e: MouseEvent) => { if (!ref.current?.contains(e.target as Node)) setOpen(false); };
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', away);
    document.addEventListener('keydown', esc);
    return () => { document.removeEventListener('mousedown', away); document.removeEventListener('keydown', esc); };
  }, [open]);

  const toggle = (v: string) => onChange(value.includes(v) ? value.filter((x) => x !== v) : [...value, v]);
  const picked = options.filter((o) => value.includes(o.value));
  const summary = picked.length === 0 ? allLabel : picked.length === 1 ? picked[0].label : `${label}: ${picked.length} selected`;

  return (
    <div className="multi" ref={ref}>
      <button type="button" className={`input multi-btn ${picked.length ? 'has-value' : ''}`} aria-haspopup="listbox"
        aria-expanded={open} aria-label={label} onClick={() => setOpen(!open)}>
        <span className="multi-text">{summary}</span>
        <span className="multi-caret" aria-hidden>▾</span>
      </button>
      {open && (
        <div className="multi-menu" role="listbox" aria-multiselectable="true" aria-label={label}>
          {options.length === 0 && <p className="muted small multi-empty">Nothing to choose from.</p>}
          {options.map((o) => (
            <label key={o.value} className="multi-opt">
              <input type="checkbox" checked={value.includes(o.value)} onChange={() => toggle(o.value)} /> {o.label}
            </label>
          ))}
          {value.length > 0 && <button type="button" className="link-btn small multi-clear" onClick={() => onChange([])}>Clear</button>}
        </div>
      )}
    </div>
  );
}

/** Remembers a filter set per page in this browser. */
export function usePersistentState<T>(key: string, initial: T): [T, (v: T) => void] {
  const [state, setState] = useState<T>(() => {
    try {
      const raw = localStorage.getItem('ft:' + key);
      return raw ? (JSON.parse(raw) as T) : initial;
    } catch {
      return initial;
    }
  });
  const set = useCallback((v: T) => {
    setState(v);
    try { localStorage.setItem('ft:' + key, JSON.stringify(v)); } catch { /* storage unavailable */ }
  }, [key]);
  return [state, set];
}
