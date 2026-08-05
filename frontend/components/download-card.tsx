"use client";

import { Download, Eye, RotateCcw, CheckCircle2, FileCheck2 } from "lucide-react";
import { Button } from "@/components/ui/button";

interface DownloadCardProps {
  fileName: string;
  downloadHref: string;
  onPreview: () => void;
  onStartOver: () => void;
}

export function DownloadCard({ fileName, downloadHref, onPreview, onStartOver }: DownloadCardProps) {
  return (
    <div className="flex flex-col gap-4 rounded-lg border border-success/30 bg-success/5 p-5 sm:flex-row sm:items-center sm:justify-between">
      <div className="flex items-center gap-3">
        <div className="flex h-11 w-11 items-center justify-center rounded-lg bg-success/15 text-success">
          <CheckCircle2 className="h-5 w-5" />
        </div>
        <div>
          <p className="font-medium text-foreground">Generated CSV Ready</p>
          <p className="flex items-center gap-1.5 text-sm text-muted-foreground">
            <FileCheck2 className="h-3.5 w-3.5" />
            {fileName}
          </p>
        </div>
      </div>
      <div className="flex flex-wrap gap-2">
        <Button variant="outline" onClick={onPreview}>
          <Eye className="h-4 w-4" />
          Preview Generated File
        </Button>
        <Button variant="ghost" onClick={onStartOver}>
          <RotateCcw className="h-4 w-4" />
          Start Over
        </Button>
        <Button asChild>
          {/* Direct browser download via Content-Disposition attachment. */}
          <a href={downloadHref} download={fileName}>
            <Download className="h-4 w-4" />
            Download CSV
          </a>
        </Button>
      </div>
    </div>
  );
}
