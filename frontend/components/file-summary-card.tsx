"use client";

import { FileSpreadsheet, Rows3, Table2, Trash2 } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import type { UploadResponse } from "@/lib/types";
import { formatBytes } from "@/lib/utils";

interface FileSummaryCardProps {
  upload: UploadResponse;
  fileSize: number;
  onRemove: () => void;
}

export function FileSummaryCard({ upload, fileSize, onRemove }: FileSummaryCardProps) {
  return (
    <div className="flex flex-col gap-4 rounded-lg border bg-card p-4 sm:flex-row sm:items-center sm:justify-between">
      <div className="flex items-center gap-3">
        <div className="flex h-11 w-11 items-center justify-center rounded-lg bg-success/12 text-success">
          <FileSpreadsheet className="h-5 w-5" />
        </div>
        <div>
          <p className="font-medium text-foreground">{upload.fileName}</p>
          <div className="mt-1 flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
            <Badge variant="muted" className="uppercase">
              {upload.fileType}
            </Badge>
            <span>{formatBytes(fileSize)}</span>
            <span className="inline-flex items-center gap-1">
              <Rows3 className="h-3 w-3" />
              {upload.rowCount} rows
            </span>
            <span className="inline-flex items-center gap-1">
              <Table2 className="h-3 w-3" />
              {upload.columns.length} columns
            </span>
          </div>
        </div>
      </div>
      <Button variant="outline" size="sm" onClick={onRemove} className="self-start sm:self-auto">
        <Trash2 className="h-4 w-4" />
        Remove file
      </Button>
    </div>
  );
}
