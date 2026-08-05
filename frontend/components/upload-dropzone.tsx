"use client";

import { useCallback, useState } from "react";
import { useDropzone, type FileRejection } from "react-dropzone";
import { UploadCloud, Loader2, FileSpreadsheet } from "lucide-react";
import { toast } from "sonner";
import { uploadFile } from "@/lib/api";
import type { UploadResponse } from "@/lib/types";
import { cn } from "@/lib/utils";

interface UploadDropzoneProps {
  onUploaded: (response: UploadResponse, file: File) => void;
}

const ACCEPT = {
  "text/csv": [".csv"],
  "application/vnd.ms-excel": [".csv"],
  "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet": [".xlsx"],
};

export function UploadDropzone({ onUploaded }: UploadDropzoneProps) {
  const [isUploading, setIsUploading] = useState(false);

  const onDrop = useCallback(
    async (accepted: File[], rejections: FileRejection[]) => {
      if (rejections.length > 0) {
        toast.error("Unsupported file", {
          description: "Only .xlsx and .csv files are accepted.",
        });
        return;
      }
      const file = accepted[0];
      if (!file) return;

      setIsUploading(true);
      try {
        const response = await uploadFile(file);
        toast.success("File uploaded", {
          description: `${response.fileName} · ${response.rowCount} rows · ${response.columns.length} columns`,
        });
        onUploaded(response, file);
      } catch (error) {
        toast.error("Upload failed", {
          description: error instanceof Error ? error.message : "Unknown error",
        });
      } finally {
        setIsUploading(false);
      }
    },
    [onUploaded],
  );

  const { getRootProps, getInputProps, isDragActive, open } = useDropzone({
    onDrop,
    accept: ACCEPT,
    multiple: false,
    maxFiles: 1,
    noClick: true,
    noKeyboard: true,
    disabled: isUploading,
  });

  return (
    <div
      {...getRootProps()}
      onClick={open}
      className={cn(
        "flex cursor-pointer flex-col items-center justify-center gap-3 rounded-xl border-2 border-dashed bg-muted/30 px-6 py-12 text-center transition-colors",
        isDragActive ? "border-primary bg-primary/5" : "border-border hover:border-primary/60 hover:bg-muted/50",
        isUploading && "pointer-events-none opacity-70",
      )}
    >
      <input {...getInputProps()} />
      <div className="flex h-14 w-14 items-center justify-center rounded-full bg-primary/10 text-primary">
        {isUploading ? <Loader2 className="h-6 w-6 animate-spin" /> : <UploadCloud className="h-6 w-6" />}
      </div>
      {isUploading ? (
        <p className="text-sm font-medium text-foreground">Uploading and reading file…</p>
      ) : (
        <>
          <div>
            <p className="text-sm font-medium text-foreground">
              {isDragActive ? "Drop the file to upload" : "Drag & drop your XLSX or CSV file"}
            </p>
            <p className="text-sm text-muted-foreground">or click to browse from your computer</p>
          </div>
          <div className="flex items-center gap-2 text-xs text-muted-foreground">
            <FileSpreadsheet className="h-3.5 w-3.5" />
            Accepted formats: .xlsx, .csv · No PDF/OCR
          </div>
        </>
      )}
    </div>
  );
}
