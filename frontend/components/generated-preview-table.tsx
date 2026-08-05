"use client";

import { useMemo, useState } from "react";
import {
  type ColumnDef,
  flexRender,
  getCoreRowModel,
  getFilteredRowModel,
  useReactTable,
} from "@tanstack/react-table";
import { Search, AlertTriangle } from "lucide-react";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Input } from "@/components/ui/input";
import { Switch } from "@/components/ui/switch";
import { Label } from "@/components/ui/label";
import { Badge } from "@/components/ui/badge";
import { StatusBadge } from "@/components/status-badge";
import { ConfidenceBadge } from "@/components/confidence-badge";
import type { ParsePreviewRow } from "@/lib/types";
import { cn } from "@/lib/utils";

interface GeneratedPreviewTableProps {
  columns: string[];
  rows: ParsePreviewRow[];
  onRowClick: (row: ParsePreviewRow) => void;
}

export function GeneratedPreviewTable({ columns, rows, onRowClick }: GeneratedPreviewTableProps) {
  const [globalFilter, setGlobalFilter] = useState("");
  const [statusFilter, setStatusFilter] = useState<string>("all");
  const [reviewOnly, setReviewOnly] = useState(false);

  const filteredData = useMemo(
    () =>
      rows.filter(
        (r) =>
          (statusFilter === "all" || r.status === statusFilter) && (!reviewOnly || r.needsReview),
      ),
    [rows, statusFilter, reviewOnly],
  );

  const tableColumns = useMemo<ColumnDef<ParsePreviewRow>[]>(() => {
    const leading: ColumnDef<ParsePreviewRow> = {
      id: "__row",
      header: "Row",
      cell: ({ row }) => {
        const r = row.original;
        return (
          <div className="flex items-center gap-2 whitespace-nowrap">
            <span className="text-xs tabular-nums text-muted-foreground">#{r.rowNumber}</span>
            <StatusBadge status={r.status} />
            {r.needsReview && <AlertTriangle className="h-3.5 w-3.5 text-warning" />}
          </div>
        );
      },
    };

    const dataColumns: ColumnDef<ParsePreviewRow>[] = columns.map((col) => ({
      id: col,
      header: col,
      accessorFn: (row) => row.cells[col] ?? "",
      cell: ({ row }) => {
        const r = row.original;
        const value = r.cells[col] ?? "";
        const isFilled = r.filledColumns.includes(col);

        if (col === "confidence") {
          return value ? <ConfidenceBadge value={Number(value)} /> : null;
        }
        if (col === "needs_review") {
          return value === "true" ? (
            <Badge variant="warning">yes</Badge>
          ) : value === "false" ? (
            <Badge variant="muted">no</Badge>
          ) : null;
        }
        if (col === "parse_method") {
          return value ? <Badge variant="secondary">{value}</Badge> : null;
        }

        return (
          <span
            className={cn(
              "block max-w-[260px] truncate",
              isFilled && "cell-filled rounded px-1.5 py-0.5",
            )}
            title={value}
          >
            {value}
          </span>
        );
      },
    }));

    return [leading, ...dataColumns];
  }, [columns]);

  const table = useReactTable({
    data: filteredData,
    columns: tableColumns,
    state: { globalFilter },
    onGlobalFilterChange: setGlobalFilter,
    getCoreRowModel: getCoreRowModel(),
    getFilteredRowModel: getFilteredRowModel(),
    globalFilterFn: (row, _columnId, value) => {
      const needle = String(value).toLowerCase();
      return Object.values(row.original.cells).some((c) =>
        (c ?? "").toLowerCase().includes(needle),
      );
    },
  });

  const visibleCount = table.getRowModel().rows.length;

  return (
    <div className="space-y-3">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div className="relative w-full sm:max-w-xs">
          <Search className="absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            placeholder="Search rows…"
            value={globalFilter}
            onChange={(e) => setGlobalFilter(e.target.value)}
            className="pl-8"
          />
        </div>
        <div className="flex items-center gap-3">
          <div className="flex items-center gap-2">
            <Label htmlFor="review-only" className="text-xs text-muted-foreground">
              Needs review
            </Label>
            <Switch id="review-only" checked={reviewOnly} onCheckedChange={setReviewOnly} />
          </div>
          <Select value={statusFilter} onValueChange={setStatusFilter}>
            <SelectTrigger className="w-[150px]">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="all">All statuses</SelectItem>
              <SelectItem value="parsed">Parsed</SelectItem>
              <SelectItem value="warning">Needs review</SelectItem>
              <SelectItem value="failed">Failed</SelectItem>
            </SelectContent>
          </Select>
        </div>
      </div>

      <div className="relative max-h-[520px] overflow-auto rounded-lg border">
        <Table>
          <TableHeader className="sticky top-0 z-10 bg-muted">
            {table.getHeaderGroups().map((headerGroup) => (
              <TableRow key={headerGroup.id} className="hover:bg-transparent">
                {headerGroup.headers.map((header) => (
                  <TableHead key={header.id} className="bg-muted">
                    {header.isPlaceholder
                      ? null
                      : flexRender(header.column.columnDef.header, header.getContext())}
                  </TableHead>
                ))}
              </TableRow>
            ))}
          </TableHeader>
          <TableBody>
            {table.getRowModel().rows.length > 0 ? (
              table.getRowModel().rows.map((row) => (
                <TableRow
                  key={row.id}
                  onClick={() => onRowClick(row.original)}
                  className="cursor-pointer"
                >
                  {row.getVisibleCells().map((cell) => (
                    <TableCell key={cell.id}>
                      {flexRender(cell.column.columnDef.cell, cell.getContext())}
                    </TableCell>
                  ))}
                </TableRow>
              ))
            ) : (
              <TableRow>
                <TableCell colSpan={tableColumns.length} className="h-24 text-center text-muted-foreground">
                  No rows match the current filters.
                </TableCell>
              </TableRow>
            )}
          </TableBody>
        </Table>
      </div>

      <div className="flex items-center justify-between text-xs text-muted-foreground">
        <span>
          Showing {visibleCount} of {rows.length} rows
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="inline-block h-3 w-3 rounded-sm bg-primary/20 ring-1 ring-inset ring-primary" />
          Highlighted cells were filled by the parser
        </span>
      </div>
    </div>
  );
}
