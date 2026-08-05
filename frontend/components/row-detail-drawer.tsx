"use client";

import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from "@/components/ui/sheet";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { Badge } from "@/components/ui/badge";
import { Separator } from "@/components/ui/separator";
import { StatusBadge } from "@/components/status-badge";
import { ConfidenceBadge } from "@/components/confidence-badge";
import type { LegalParseResult, ParsePreviewRow } from "@/lib/types";

interface RowDetailDrawerProps {
  row: ParsePreviewRow | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}

const FIELD_LABELS: { key: keyof LegalParseResult; label: string }[] = [
  { key: "Lot", label: "Lot" },
  { key: "LowLot", label: "Low Lot" },
  { key: "HighLot", label: "High Lot" },
  { key: "Block", label: "Block" },
  { key: "partial", label: "Partial / Fraction" },
  { key: "Sub", label: "Sub" },
  { key: "SubName", label: "Sub Name" },
  { key: "SubName_NoFiling", label: "Sub Name (No Filing)" },
  { key: "Filing", label: "Filing" },
  { key: "Amendment", label: "Amendment" },
  { key: "Phase", label: "Phase" },
  { key: "Section", label: "Section" },
  { key: "Township", label: "Township" },
  { key: "QuarterSection", label: "Quarter Section" },
  { key: "Tract", label: "Tract" },
  { key: "Parcel", label: "Parcel" },
  { key: "Replat", label: "Replat" },
];

export function RowDetailDrawer({ row, open, onOpenChange }: RowDetailDrawerProps) {
  return (
    <Sheet open={open} onOpenChange={onOpenChange}>
      <SheetContent side="right" className="w-full sm:max-w-lg">
        {row && (
          <>
            <SheetHeader>
              <div className="flex items-center gap-2">
                <SheetTitle>Row #{row.rowNumber}</SheetTitle>
                <StatusBadge status={row.status} />
              </div>
              <SheetDescription>Parsed field detail and provenance for this row.</SheetDescription>
            </SheetHeader>

            <div className="flex flex-col gap-5 px-6 pb-8">
              <div>
                <p className="mb-1 text-xs font-medium uppercase tracking-wide text-muted-foreground">
                  Original legal description
                </p>
                <p className="rounded-md border bg-muted/40 p-3 text-sm">
                  {row.legalDescription || <span className="italic text-muted-foreground">(blank)</span>}
                </p>
              </div>

              <div className="flex flex-wrap items-center gap-2 text-sm">
                <Badge variant="secondary">method: {row.parseMethod}</Badge>
                <span className="inline-flex items-center gap-1.5">
                  confidence <ConfidenceBadge value={row.confidence} />
                </span>
                {row.needsReview && <Badge variant="warning">needs review</Badge>}
              </div>

              {row.result.review_reason && (
                <div className="rounded-md border border-warning/30 bg-warning/10 p-3 text-sm text-foreground">
                  <span className="font-medium">Review reason: </span>
                  {row.result.review_reason}
                </div>
              )}

              <Tabs defaultValue="fields">
                <TabsList className="grid w-full grid-cols-3">
                  <TabsTrigger value="fields">Fields</TabsTrigger>
                  <TabsTrigger value="spans">Source spans</TabsTrigger>
                  <TabsTrigger value="json">Raw JSON</TabsTrigger>
                </TabsList>

                <TabsContent value="fields">
                  <dl className="divide-y rounded-md border">
                    {FIELD_LABELS.map(({ key, label }) => {
                      const value = row.result[key];
                      const display =
                        value === null || value === undefined || value === "" || value === "NONE"
                          ? null
                          : String(value);
                      return (
                        <div key={key} className="flex items-start justify-between gap-4 px-3 py-2">
                          <dt className="text-sm text-muted-foreground">{label}</dt>
                          <dd className="text-right text-sm font-medium">
                            {display ?? <span className="italic text-muted-foreground">null</span>}
                          </dd>
                        </div>
                      );
                    })}
                  </dl>
                </TabsContent>

                <TabsContent value="spans">
                  {row.result.source_spans.length > 0 ? (
                    <div className="space-y-2">
                      {row.result.source_spans.map((span, i) => (
                        <div key={i} className="rounded-md border p-3 text-sm">
                          <div className="mb-1 flex items-center gap-2">
                            <Badge variant="outline">{span.field_name}</Badge>
                            <span className="font-medium">{span.value}</span>
                          </div>
                          <p className="text-xs text-muted-foreground">
                            matched: <span className="font-mono">&ldquo;{span.source_span}&rdquo;</span>
                          </p>
                        </div>
                      ))}
                    </div>
                  ) : (
                    <p className="px-1 py-6 text-center text-sm text-muted-foreground">
                      No source spans recorded for this row.
                    </p>
                  )}
                </TabsContent>

                <TabsContent value="json">
                  <Separator className="mb-2" />
                  <pre className="max-h-[320px] overflow-auto rounded-md border bg-muted/40 p-3 text-xs">
                    {row.foundryRawJson
                      ? row.foundryRawJson
                      : JSON.stringify(row.result, null, 2)}
                  </pre>
                  <p className="mt-2 text-xs text-muted-foreground">
                    {row.foundryRawJson
                      ? "Raw structured output returned by Foundry for this row."
                      : "Deterministic regex result (Foundry was not invoked for this row)."}
                  </p>
                </TabsContent>
              </Tabs>
            </div>
          </>
        )}
      </SheetContent>
    </Sheet>
  );
}
