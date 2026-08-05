"use client";

import { Cpu, GitBranch, Check } from "lucide-react";
import { Label } from "@/components/ui/label";
import { Switch } from "@/components/ui/switch";
import type { ParserMode } from "@/lib/types";
import { cn } from "@/lib/utils";

interface ParserModeSelectorProps {
  mode: ParserMode;
  onModeChange: (mode: ParserMode) => void;
  overwrite: boolean;
  onOverwriteChange: (value: boolean) => void;
}

const MODES: {
  id: ParserMode;
  title: string;
  description: string;
  icon: typeof Cpu;
  badge: string;
}[] = [
  {
    id: "RegexPlusFoundry",
    title: "Regex + Foundry Fallback",
    description:
      "Deterministic regex parses every row first. Only failed, partial, or ambiguous rows escalate to Foundry. Best for the realistic Value Check architecture.",
    icon: GitBranch,
    badge: "Recommended",
  },
  {
    id: "Foundry",
    title: "Foundry Parser",
    description:
      "Every row is sent to Azure OpenAI / Foundry Structured Outputs. Best for demoing pure AI extraction.",
    icon: Cpu,
    badge: "AI-first",
  },
  {
    id: "RegexVsFoundry",
    title: "Regex vs Foundry",
    description:
      "Runs deterministic regex and Foundry independently for every legal-description row, then writes side-by-side comparison columns such as Lot_regex and Lot_foundry.",
    icon: GitBranch,
    badge: "Compare",
  },
];

export function ParserModeSelector({
  mode,
  onModeChange,
  overwrite,
  onOverwriteChange,
}: ParserModeSelectorProps) {
  return (
    <div className="space-y-4">
      <div className="grid gap-3 lg:grid-cols-3">
        {MODES.map((m) => {
          const Icon = m.icon;
          const selected = mode === m.id;
          return (
            <button
              key={m.id}
              type="button"
              onClick={() => onModeChange(m.id)}
              className={cn(
                "relative flex flex-col items-start gap-2 rounded-lg border p-4 text-left transition-colors",
                selected
                  ? "border-primary bg-primary/5 ring-1 ring-primary"
                  : "border-border bg-card hover:border-primary/50 hover:bg-muted/40",
              )}
            >
              <div className="flex w-full items-center justify-between">
                <div className="flex items-center gap-2">
                  <Icon className={cn("h-4 w-4", selected ? "text-primary" : "text-muted-foreground")} />
                  <span className="font-medium">{m.title}</span>
                </div>
                <span
                  className={cn(
                    "rounded-full px-2 py-0.5 text-[10px] font-semibold uppercase tracking-wide",
                    selected ? "bg-primary text-primary-foreground" : "bg-muted text-muted-foreground",
                  )}
                >
                  {m.badge}
                </span>
              </div>
              <p className="text-xs text-muted-foreground">{m.description}</p>
              {selected && (
                <span className="absolute right-3 top-3 hidden">
                  <Check className="h-4 w-4 text-primary" />
                </span>
              )}
            </button>
          );
        })}
      </div>

      <div className="flex items-center justify-between rounded-lg border bg-muted/30 p-4">
        <div className="space-y-0.5">
          <Label htmlFor="overwrite-toggle">Overwrite existing parsed values</Label>
          <p className="text-xs text-muted-foreground">
            When off (default), cells that already contain a value are preserved.
          </p>
        </div>
        <Switch id="overwrite-toggle" checked={overwrite} onCheckedChange={onOverwriteChange} />
      </div>
    </div>
  );
}
