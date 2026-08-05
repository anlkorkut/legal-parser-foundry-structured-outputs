import { ScrollText, ShieldCheck } from "lucide-react";

export function AppHeader() {
  return (
    <header className="border-b bg-card">
      <div className="container flex items-center justify-between gap-4 py-4">
        <div className="flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-lg bg-primary text-primary-foreground">
            <ScrollText className="h-5 w-5" />
          </div>
          <div>
            <h1 className="text-lg font-semibold leading-tight tracking-tight">
              Value Check Legal Description Parser
            </h1>
            <p className="text-sm text-muted-foreground">
              Upload XLSX or CSV files, extract legal-description fields, and generate a completed CSV.
            </p>
          </div>
        </div>
        <div className="hidden items-center gap-2 rounded-full border bg-secondary px-3 py-1.5 text-xs font-medium text-secondary-foreground md:flex">
          <ShieldCheck className="h-3.5 w-3.5 text-success" />
          Foundry-assisted · Title &amp; Escrow Workflow
        </div>
      </div>
    </header>
  );
}
