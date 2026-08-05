import type {
  AnalyzeColumnsResponse,
  ParseJobStatus,
  ParsePreviewResponse,
  ParserMode,
  ParseStartResponse,
  UploadResponse,
} from "./types";

export const API_BASE_URL =
  process.env.NEXT_PUBLIC_API_BASE_URL?.replace(/\/$/, "") ?? "";

async function parseError(response: Response): Promise<string> {
  try {
    const data = await response.json();
    if (data && typeof data.error === "string") return data.error;
    return `Request failed (${response.status})`;
  } catch {
    return `Request failed (${response.status})`;
  }
}

export async function uploadFile(file: File): Promise<UploadResponse> {
  const form = new FormData();
  form.append("file", file);
  const response = await fetch(`${API_BASE_URL}/api/files/upload`, {
    method: "POST",
    body: form,
  });
  if (!response.ok) throw new Error(await parseError(response));
  return response.json();
}

export async function analyzeColumns(fileId: string): Promise<AnalyzeColumnsResponse> {
  const response = await fetch(`${API_BASE_URL}/api/files/analyze-columns`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ fileId }),
  });
  if (!response.ok) throw new Error(await parseError(response));
  return response.json();
}

export async function startParse(input: {
  fileId: string;
  legalDescriptionColumn: string;
  parserMode: ParserMode;
  overwriteExistingValues: boolean;
}): Promise<ParseStartResponse> {
  const response = await fetch(`${API_BASE_URL}/api/parse`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(input),
  });
  if (!response.ok) throw new Error(await parseError(response));
  return response.json();
}

export async function getStatus(parseJobId: string): Promise<ParseJobStatus> {
  const response = await fetch(`${API_BASE_URL}/api/parse/${parseJobId}/status`);
  if (!response.ok) throw new Error(await parseError(response));
  return response.json();
}

export async function getPreview(parseJobId: string, take = 100): Promise<ParsePreviewResponse> {
  const response = await fetch(`${API_BASE_URL}/api/parse/${parseJobId}/preview?take=${take}`);
  if (!response.ok) throw new Error(await parseError(response));
  return response.json();
}

export function downloadUrl(parseJobId: string): string {
  return `${API_BASE_URL}/api/parse/${parseJobId}/download`;
}
