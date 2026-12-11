import type { ActionStatus, InvoiceStatus } from './types';

const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** "2026-10" → "Oct 2026" */
export function monthLabel(key: string | null | undefined): string {
  if (!key) return '';
  const [y, m] = key.split('-').map(Number);
  return `${MONTHS[m - 1]} ${y}`;
}

export function shiftMonth(key: string, delta: number): string {
  const [y, m] = key.split('-').map(Number);
  const d = new Date(y, m - 1 + delta, 1);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}`;
}

/** "2026-10-03" → "03 Oct 2026" */
export function fmtDate(iso: string | null | undefined): string {
  if (!iso) return '';
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  return `${String(d).padStart(2, '0')} ${MONTHS[m - 1]} ${y}`;
}

/** ISO timestamp → "03 Oct 2026, 4:05 pm" in the viewer's local time. */
export function fmtDateTime(iso: string | null | undefined): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const time = d.toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit', hour12: true });
  return `${String(d.getDate()).padStart(2, '0')} ${MONTHS[d.getMonth()]} ${d.getFullYear()}, ${time}`;
}

export function todayIso(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

const inr = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 });
export const fmtAmount = (n: number | null | undefined) => (n === null || n === undefined ? '' : '₹\u00A0' + inr.format(n));

export const invoiceLabel: Record<InvoiceStatus, string> = {
  Pending: 'Pending',
  ToBeRaised: 'To be raised',
  OnHold: 'On hold',
  Raised: 'Raised',
  NotRequired: 'Not required',
};

export const actionLabel: Record<ActionStatus, string> = {
  Open: 'Open',
  InProgress: 'In progress',
  Done: 'Done',
  Cancelled: 'Cancelled',
};

export const INVOICE_STATUSES: InvoiceStatus[] = ['Pending', 'ToBeRaised', 'OnHold', 'Raised', 'NotRequired'];
export const ACTION_STATUSES: ActionStatus[] = ['Open', 'InProgress', 'Done', 'Cancelled'];
