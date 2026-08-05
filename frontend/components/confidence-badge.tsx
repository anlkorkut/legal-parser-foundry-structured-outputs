import { Badge } from "@/components/ui/badge";

export function ConfidenceBadge({ value }: { value: number }) {
  const pct = Math.round(value * 100);
  const variant = value >= 0.85 ? "success" : value >= 0.7 ? "default" : value > 0 ? "warning" : "muted";
  return <Badge variant={variant}>{pct}%</Badge>;
}
