"use client";

import { Sparkles, Columns3, PlusCircle } from "lucide-react";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Badge } from "@/components/ui/badge";
import { Label } from "@/components/ui/label";
import { ConfidenceBadge } from "@/components/confidence-badge";
import type { AnalyzeColumnsResponse } from "@/lib/types";

interface ColumnMappingCardProps {
  analysis: AnalyzeColumnsResponse;
  selectedColumn: string;
  onSelectColumn: (column: string) => void;
}

export function ColumnMappingCard({ analysis, selectedColumn, onSelectColumn }: ColumnMappingCardProps) {
  const autoDetected = analysis.detectedLegalColumn;
  const isAuto = selectedColumn === autoDetected;

  return (
    <div className="space-y-5">
      <div className="space-y-2">
        <div className="flex items-center justify-between">
          <Label htmlFor="legal-column">Legal Description Column</Label>
          {autoDetected && (
            <span className="inline-flex items-center gap-1.5 text-xs text-muted-foreground">
              <Sparkles className="h-3.5 w-3.5 text-primary" />
              Auto-detected
              <ConfidenceBadge value={analysis.detectionConfidence} />
            </span>
          )}
        </div>
        <Select value={selectedColumn} onValueChange={onSelectColumn}>
          <SelectTrigger id="legal-column" className="w-full">
            <SelectValue placeholder="Select the legal-description column" />
          </SelectTrigger>
          <SelectContent>
            {analysis.allColumns.map((col) => (
              <SelectItem key={col} value={col}>
                {col}
                {col === autoDetected ? "  ·  suggested" : ""}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <p className="text-xs text-muted-foreground">
          {isAuto
            ? "Using the auto-detected column. You can override it above."
            : "Manually selected column. The parser will read legal descriptions from here."}
        </p>
      </div>

      <div className="grid gap-4 sm:grid-cols-2">
        <div className="rounded-lg border bg-muted/30 p-4">
          <div className="mb-2 flex items-center gap-2 text-sm font-medium">
            <Columns3 className="h-4 w-4 text-muted-foreground" />
            Output columns found ({analysis.outputColumnsFound.length})
          </div>
          {analysis.outputColumnsFound.length > 0 ? (
            <div className="flex flex-wrap gap-1.5">
              {analysis.outputColumnsFound.map((col) => (
                <Badge key={col} variant="secondary">
                  {col}
                </Badge>
              ))}
            </div>
          ) : (
            <p className="text-xs text-muted-foreground">None present — all will be added.</p>
          )}
        </div>

        <div className="rounded-lg border bg-muted/30 p-4">
          <div className="mb-2 flex items-center gap-2 text-sm font-medium">
            <PlusCircle className="h-4 w-4 text-muted-foreground" />
            Will be added ({analysis.outputColumnsMissing.length})
          </div>
          {analysis.outputColumnsMissing.length > 0 ? (
            <div className="flex flex-wrap gap-1.5">
              {analysis.outputColumnsMissing.map((col) => (
                <Badge key={col} variant="default">
                  {col}
                </Badge>
              ))}
            </div>
          ) : (
            <p className="text-xs text-muted-foreground">All output columns already exist.</p>
          )}
        </div>
      </div>
    </div>
  );
}
