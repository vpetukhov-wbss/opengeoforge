export function OverviewMetric({ label, value, note }: { label: string; value: string; note: string }) {
  return <section className="panel overview-metric" aria-label={label}>
    <h2>{label}</h2><strong>{value}</strong><p>{note}</p>
  </section>;
}
