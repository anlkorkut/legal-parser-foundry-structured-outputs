// TypeScript shapes mirroring the ASP.NET Core API DTOs.

export type ParserMode = "Foundry" | "RegexPlusFoundry" | "RegexVsFoundry";

export interface SourceSpan {
  field_name: string;
  value: string;
  source_span: string;
}

export interface LegalParseResult {
  Sub: string | null;
  SubName: string | null;
  SubName_NoFiling: string | null;
  Filing: string | null;
  Amendment: string | null;
  Replat: string | null;
  Phase: string | null;
  Block: string | null;
  Lot: string | null;
  HighLot: string | null;
  LowLot: string | null;
  Tract: string | null;
  Parcel: string | null;
  Section: string | null;
  Township: string | null;
  QuarterSection: string | null;
  partial: string | null;
  confidence: number;
  needs_review: boolean;
  review_reason: string;
  source_spans: SourceSpan[];
  parse_method: string;
}

export interface UploadResponse {
  fileId: string;
  fileName: string;
  fileType: string;
  rowCount: number;
  columns: string[];
  previewRows: Record<string, string | null>[];
}

export interface ColumnCandidate {
  column: string;
  confidence: number;
  reason: string | null;
}

export interface AnalyzeColumnsResponse {
  fileId: string;
  detectedLegalColumn: string | null;
  detectionConfidence: number;
  candidates: ColumnCandidate[];
  outputColumnsFound: string[];
  outputColumnsMissing: string[];
  allColumns: string[];
}

export interface ParseJobStatus {
  parseJobId: string;
  status: "Queued" | "Running" | "Completed" | "Failed";
  totalRows: number;
  processedRows: number;
  successRows: number;
  warningRows: number;
  failedRows: number;
  regexRows: number;
  foundryRows: number;
  outputFileName: string | null;
  error: string | null;
}

export interface ParseStartResponse {
  parseJobId: string;
  status: ParseJobStatus;
}

export interface ParsePreviewRow {
  rowNumber: number;
  status: "parsed" | "warning" | "failed";
  legalDescription: string;
  needsReview: boolean;
  confidence: number;
  parseMethod: string;
  filledColumns: string[];
  cells: Record<string, string | null>;
  result: LegalParseResult;
  foundryRawJson: string | null;
}

export interface ParsePreviewResponse {
  parseJobId: string;
  columns: string[];
  totalRows: number;
  returnedRows: number;
  rows: ParsePreviewRow[];
}

export type WorkflowStep = "upload" | "map" | "parse" | "preview" | "download";
