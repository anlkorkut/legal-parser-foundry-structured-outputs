import { CheckCircle2, AlertTriangle, XCircle } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";

export function StatusBadge({ status, className }: { status: string; className?: string }) {
  if (status === "parsed") {
    return (
      <Badge variant="success" className={className}>
        <CheckCircle2 className="h-3 w-3" />
        Parsed
      </Badge>
    );
  }
  if (status === "warning") {
    return (
      <Badge variant="warning" className={className}>
        <AlertTriangle className="h-3 w-3" />
        Review
      </Badge>
    );
  }
  return (
    <Badge variant="destructive" className={cn(className)}>
      <XCircle className="h-3 w-3" />
      Failed
    </Badge>
  );
}
