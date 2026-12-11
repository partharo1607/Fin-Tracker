const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** Ledger-tab month picker: one year of tabs, arrows to change year. */
export default function MonthStrip({ value, current, onChange }: { value: string; current: string; onChange: (m: string) => void }) {
  const [year, month] = value.split('-').map(Number);
  const [curY, curM] = current.split('-').map(Number);
  const key = (y: number, m: number) => `${y}-${String(m).padStart(2, '0')}`;
  const isFuture = (y: number, m: number) => y > curY || (y === curY && m > curM + 1);

  return (
    <div className="month-strip" role="tablist" aria-label="Month">
      <button className="month-year-btn" onClick={() => onChange(key(year - 1, month))} aria-label="Previous year">‹</button>
      <span className="month-year">{year}</span>
      <div className="month-tabs">
        {MONTHS.map((label, i) => {
          const m = i + 1;
          const selected = m === month;
          return (
            <button key={label} role="tab" aria-selected={selected}
              className={`month-tab ${selected ? 'is-on' : ''} ${year === curY && m === curM ? 'is-current' : ''}`}
              disabled={isFuture(year, m)}
              onClick={() => onChange(key(year, m))}>
              {label}
            </button>
          );
        })}
      </div>
      <button className="month-year-btn" onClick={() => onChange(isFuture(year + 1, month) ? current : key(year + 1, month))}
        disabled={year >= curY} aria-label="Next year">›</button>
      {value !== current && (
        <button className="btn btn-ghost btn-small" onClick={() => onChange(current)}>This month</button>
      )}
    </div>
  );
}
