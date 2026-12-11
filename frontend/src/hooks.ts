import { useQuery } from '@tanstack/react-query';
import { api } from './api';
import { todayIso } from './format';

/** Current month as reported by the server (IST), falling back to the browser's clock. */
export function useCurrentMonth(): string {
  const meta = useQuery({ queryKey: ['meta'], queryFn: api.meta, staleTime: 60 * 60_000 });
  return meta.data?.currentMonth ?? todayIso().slice(0, 7);
}

/** Turns string filter values into API params. */
export function toParams(f: Record<string, string | undefined>) {
  const out: Record<string, string> = {};
  for (const [k, v] of Object.entries(f)) if (v) out[k] = v;
  return out;
}
