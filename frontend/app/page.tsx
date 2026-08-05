"use client";

import { useRef, useState } from "react";
import { ArrowRight, Loader2, Play, UploadCloud } from "lucide-react";
import { toast } from "sonner";
import { AppHeader } from "@/components/app-header";
import { Stepper } from "@/components/stepper";
import { UploadDropzone } from "@/components/upload-dropzone";
import { FileSummaryCard } from "@/components/file-summary-card";
import { ColumnMappingCard } from "@/components/column-mapping-card";
import { ParserModeSelector } from "@/components/parser-mode-selector";
import { ParseProgressCard } from "@/components/parse-progress-card";
import { GeneratedPreviewTable } from "@/components/generated-preview-table";
import { RowDetailDrawer } from "@/components/row-detail-drawer";
import { DownloadCard } from "@/components/download-card";
import {
  Card,
  CardContent,
  CardDescription,
  CardHeader,
  CardTitle,
} from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { analyzeColumns, downloadUrl, getPreview, getStatus, startParse } from "@/lib/api";
import type {
  AnalyzeColumnsResponse,
  ParseJobStatus,
  ParsePreviewResponse,
  ParsePreviewRow,
  ParserMode,
  UploadResponse,
  WorkflowStep,
} from "@/lib/types";

export default function Home() {
  const [step, setStep] = useState<WorkflowStep>("upload");
  const [upload, setUpload] = useState<UploadResponse | null>(null);
  const [fileSize, setFileSize] = useState(0);
  const [analysis, setAnalysis] = useState<AnalyzeColumnsResponse | null>(null);
  const [selectedColumn, setSelectedColumn] = useState("");
  const [mode, setMode] = useState<ParserMode>("RegexPlusFoundry");
  const [overwrite, setOverwrite] = useState(false);

  const [isAnalyzing, setIsAnalyzing] = useState(false);
  const [isParsing, setIsParsing] = useState(false);
  const [status, setStatus] = useState<ParseJobStatus | null>(null);
  const [preview, setPreview] = useState<ParsePreviewResponse | null>(null);
  const [parseJobId, setParseJobId] = useState<string | null>(null);

  const [drawerRow, setDrawerRow] = useState<ParsePreviewRow | null>(null);
  const [drawerOpen, setDrawerOpen] = useState(false);

  const previewRef = useRef<HTMLDivElement>(null);

  async function handleUploaded(response: UploadResponse, file: File) {
    setUpload(response);
    setFileSize(file.size);
    setIsAnalyzing(true);
    try {
      const result = await analyzeColumns(response.fileId);
      setAnalysis(result);
      setSelectedColumn(result.detectedLegalColumn ?? result.allColumns[0] ?? "");
      setStep("map");
    } catch (error) {
      toast.error("Column analysis failed", {
        description: error instanceof Error ? error.message : "Unknown error",
      });
    } finally {
      setIsAnalyzing(false);
    }
  }

  async function handleRunParser() {
    if (!upload || !selectedColumn) return;
    setStep("parse");
    setIsParsing(true);
    setStatus({
      parseJobId: "",
      status: "Running",
      totalRows: upload.rowCount,
      processedRows: 0,
      successRows: 0,
      warningRows: 0,
      failedRows: 0,
      regexRows: 0,
      foundryRows: 0,
      outputFileName: null,
      error: null,
    });

    try {
      const start = await startParse({
        fileId: upload.fileId,
        legalDescriptionColumn: selectedColumn,
        parserMode: mode,
        overwriteExistingValues: overwrite,
      });
      setParseJobId(start.parseJobId);
      setStatus(start.status);

      // Poll the job status for live progress until it completes or fails.
      let current = start.status;
      let polls = 0;
      while ((current.status === "Running" || current.status === "Queued") && polls < 1200) {
        await new Promise((resolve) => setTimeout(resolve, 700));
        current = await getStatus(start.parseJobId);
        setStatus(current);
        polls++;
      }

      if (current.status === "Failed") {
        toast.error("Parsing failed", { description: current.error ?? "Unknown error" });
        setStep("map");
        return;
      }

      const previewResult = await getPreview(start.parseJobId, 100);
      setPreview(previewResult);
      setStep("preview");
      toast.success("Parsing complete", {
        description: `${current.successRows} parsed · ${current.warningRows} need review · ${current.failedRows} failed`,
      });
    } catch (error) {
      toast.error("Parsing failed", {
        description: error instanceof Error ? error.message : "Unknown error",
      });
      setStep("map");
    } finally {
      setIsParsing(false);
    }
  }

  function handleStartOver() {
    setStep("upload");
    setUpload(null);
    setFileSize(0);
    setAnalysis(null);
    setSelectedColumn("");
    setMode("RegexPlusFoundry");
    setOverwrite(false);
    setStatus(null);
    setPreview(null);
    setParseJobId(null);
  }

  function handleRowClick(row: ParsePreviewRow) {
    setDrawerRow(row);
    setDrawerOpen(true);
  }

  function scrollToPreview() {
    previewRef.current?.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  return (
    <div className="min-h-screen bg-background">
      <AppHeader />

      <main className="container max-w-5xl space-y-6 py-8">
        <div className="rounded-xl border bg-card p-4 shadow-sm">
          <Stepper current={step} />
        </div>

        {/* Step 1 — Upload */}
        {step === "upload" && (
          <Card>
            <CardHeader>
              <CardTitle className="flex items-center gap-2">
                <UploadCloud className="h-4 w-4 text-primary" />
                Upload file
              </CardTitle>
              <CardDescription>
                Drag and drop a legal-description spreadsheet (.xlsx or .csv). No PDF, OCR, or
                Document Intelligence is used.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <UploadDropzone onUploaded={handleUploaded} />
            </CardContent>
          </Card>
        )}

        {/* File summary (persists after upload) */}
        {upload && step !== "upload" && (
          <FileSummaryCard upload={upload} fileSize={fileSize} onRemove={handleStartOver} />
        )}

        {isAnalyzing && (
          <div className="flex items-center justify-center gap-2 py-8 text-sm text-muted-foreground">
            <Loader2 className="h-4 w-4 animate-spin" />
            Detecting the legal-description column…
          </div>
        )}

        {/* Step 2 + 3 — Map columns & choose parser mode */}
        {step === "map" && analysis && (
          <>
            <Card>
              <CardHeader>
                <CardTitle>Column mapping</CardTitle>
                <CardDescription>
                  Confirm the legal-description column and review which output columns will be
                  filled or added.
                </CardDescription>
              </CardHeader>
              <CardContent>
                <ColumnMappingCard
                  analysis={analysis}
                  selectedColumn={selectedColumn}
                  onSelectColumn={setSelectedColumn}
                />
              </CardContent>
            </Card>

            <Card>
              <CardHeader>
                <CardTitle>Parser mode</CardTitle>
                <CardDescription>
                  Choose how rows are processed. Deterministic regex is fast and free; Foundry adds
                  AI extraction for ambiguous rows.
                </CardDescription>
              </CardHeader>
              <CardContent>
                <ParserModeSelector
                  mode={mode}
                  onModeChange={setMode}
                  overwrite={overwrite}
                  onOverwriteChange={setOverwrite}
                />
              </CardContent>
            </Card>

            <div className="flex justify-end">
              <Button size="lg" onClick={handleRunParser} disabled={!selectedColumn}>
                <Play className="h-4 w-4" />
                Run Parser
                <ArrowRight className="h-4 w-4" />
              </Button>
            </div>
          </>
        )}

        {/* Step 4 — Parsing progress */}
        {step === "parse" && status && (
          <Card>
            <CardHeader>
              <CardTitle>Parsing</CardTitle>
              <CardDescription>
                Reading each legal description, extracting fields, and filling empty output cells.
              </CardDescription>
            </CardHeader>
            <CardContent>
              <ParseProgressCard status={status} isParsing={isParsing} />
            </CardContent>
          </Card>
        )}

        {/* Step 5 + 6 — Preview & download */}
        {step === "preview" && preview && status && parseJobId && (
          <>
            <DownloadCard
              fileName={status.outputFileName ?? "valuecheck_parsed.csv"}
              downloadHref={downloadUrl(parseJobId)}
              onPreview={scrollToPreview}
              onStartOver={handleStartOver}
            />

            <Card>
              <CardHeader>
                <CardTitle>Parse summary</CardTitle>
                <CardDescription>
                  Deterministic regex handled the clean rows; ambiguous rows are flagged for review
                  {status.foundryRows > 0 ? " and escalated to Foundry." : "."}
                </CardDescription>
              </CardHeader>
              <CardContent>
                <ParseProgressCard status={status} isParsing={false} />
              </CardContent>
            </Card>

            <Card ref={previewRef}>
              <CardHeader>
                <CardTitle>Generated output preview</CardTitle>
                <CardDescription>
                  First {preview.returnedRows} of {preview.totalRows} rows. Highlighted cells were
                  written by the parser. Click a row for full detail.
                </CardDescription>
              </CardHeader>
              <CardContent>
                <GeneratedPreviewTable
                  columns={preview.columns}
                  rows={preview.rows}
                  onRowClick={handleRowClick}
                />
              </CardContent>
            </Card>
          </>
        )}

        <p className="px-1 pb-4 text-center text-xs text-muted-foreground">
          Value Check POC · Deterministic regex + Foundry Structured Outputs · This tool structures
          legal-description text only and does not provide legal advice or title-policy decisions.
        </p>
      </main>

      <RowDetailDrawer row={drawerRow} open={drawerOpen} onOpenChange={setDrawerOpen} />
    </div>
  );
}
