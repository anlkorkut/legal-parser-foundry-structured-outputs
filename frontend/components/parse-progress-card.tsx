"use client";

import { CheckCircle2, AlertTriangle, XCircle, Cpu, GitBranch, Loader2 } from "lucide-react";
import { Progress } from "@/components/ui/progress";
import type { ParseJobStatus } from "@/lib/types";
import { cn } from "@/lib/utils";

interface ParseProgressCardProps {
  status: ParseJobStatus;
  isParsing: boolean;
}

export function ParseProgressCard({ status, isParsing }: ParseProgressCardProps) {
  const pct = status.totalRows > 0 ? Math.round((status.processedRows / status.totalRows) * 100) : 0;

  const tiles = [
    { label: "Parsed", value: status.successRows, icon: CheckCircle2, color: "text-success" },
    { label: "Needs review", value: status.warningRows, icon: AlertTriangle, color: "text-warning" },
    { label: "Failed", value: status.failedRows, icon: XCircle, color: "text-destructive" },
    { label: "Regex", value: status.regexRows, icon: GitBranch, color: "text-primary" },
    { label: "Foundry", value: status.foundryRows, icon: Cpu, color: "text-primary" },
  ];

  return (
    <div className="space-y-4">
      <div className="space-y-2">
        <div className="flex items-center justify-between text-sm">
          <span className="flex items-center gap-2 font-medium">
            {isParsing && <Loader2 className="h-4 w-4 animate-spin text-primary" />}
            {isParsing ? "Parsing rows…" : status.status === "Completed" ? "Parsing complete" : status.status}
          </span>
          <span className="text-muted-foreground">
            {status.processedRows}/{status.totalRows} rows · {pct}%
          </span>
        </div>
        <Progress value={pct} />
      </div>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-5">
        {tiles.map((tile) => {
          const Icon = tile.icon;
          return (
            <div key={tile.label} className="rounded-lg border bg-card p-3">
              <div className="flex items-center gap-2 text-xs text-muted-foreground">
                <Icon className={cn("h-3.5 w-3.5", tile.color)} />
                {tile.label}
              </div>
              <div className="mt-1 text-2xl font-semibold tabular-nums">{tile.value}</div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
