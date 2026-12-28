"use client";

import * as React from "react";
import { Download, ExternalLink, FileText, Loader2, Maximize2, RefreshCw } from "lucide-react";
import { Button } from "@/components/ui/button";
import { FilePreviewModal } from "@/components/common/FilePreviewModal";
import { PdfInlineViewer } from "@/components/common/PdfInlineViewer";
import { invoicesApi } from "@/lib/api-client";

interface InvoicePdfInlinePanelProps {
  invoiceId: string;
  invoiceCode: string;
  refreshKey?: string | number;
}

export function InvoicePdfInlinePanel({
  invoiceId,
  invoiceCode,
  refreshKey,
}: InvoicePdfInlinePanelProps) {
  const [pdfUrl, setPdfUrl] = React.useState<string | null>(null);
  const [loading, setLoading] = React.useState(true);
  const [error, setError] = React.useState<string | null>(null);
  const [fullscreenOpen, setFullscreenOpen] = React.useState(false);
  const [reloadTick, setReloadTick] = React.useState(0);

  React.useEffect(() => {
    let active = true;
    let objectUrl: string | null = null;

    setLoading(true);
    setError(null);

    void invoicesApi
      .getPdfBlob(invoiceId)
      .then((blob) => {
        if (!active) return;
        const pdfBlob = blob.type === "application/pdf" ? blob : new Blob([blob], { type: "application/pdf" });
        objectUrl = URL.createObjectURL(pdfBlob);
        setPdfUrl(objectUrl);
      })
      .catch(() => {
        if (!active) return;
        setPdfUrl(null);
        setError("Không thể tải bản PDF hóa đơn.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [invoiceId, refreshKey, reloadTick]);

  const fileName = `HoaDon_${invoiceCode}.pdf`;

  const handleDownload = () => {
    if (!pdfUrl) return;
    const anchor = document.createElement("a");
    anchor.href = pdfUrl;
    anchor.download = fileName;
    document.body.appendChild(anchor);
    anchor.click();
    document.body.removeChild(anchor);
  };

  return (
    <div className="rounded-xl border border-border overflow-hidden bg-card">
      <div className="flex flex-wrap items-center justify-between gap-2 px-3.5 py-2.5 border-b border-border bg-muted/40">
        <div className="flex items-center gap-2 text-xs font-semibold text-foreground">
          <FileText className="h-4 w-4 text-primary shrink-0" />
          <span>Hóa đơn PDF</span>
        </div>
        <div className="flex flex-wrap items-center gap-1.5">
          <Button
            type="button"
            size="sm"
            variant="outline"
            disabled={!pdfUrl || loading}
            onClick={() => setFullscreenOpen(true)}
            className="h-8 gap-1 text-xs"
          >
            <Maximize2 className="h-3.5 w-3.5" />
            Toàn màn hình
          </Button>
          <Button
            type="button"
            size="sm"
            variant="outline"
            disabled={!pdfUrl || loading}
            onClick={() => {
              if (pdfUrl) window.open(pdfUrl, "_blank", "noopener,noreferrer");
            }}
            className="h-8 gap-1 text-xs"
          >
            <ExternalLink className="h-3.5 w-3.5" />
            Mở tab mới
          </Button>
          <Button
            type="button"
            size="sm"
            variant="outline"
            disabled={!pdfUrl || loading}
            onClick={handleDownload}
            className="h-8 gap-1 text-xs"
          >
            <Download className="h-3.5 w-3.5" />
            Tải xuống
          </Button>
        </div>
      </div>

      {loading ? (
        <div className="h-[360px] flex items-center justify-center gap-2 text-xs text-muted-foreground bg-muted/10">
          <Loader2 className="h-4 w-4 animate-spin text-primary" />
          <span>Đang tạo hóa đơn PDF...</span>
        </div>
      ) : error || !pdfUrl ? (
        <div className="h-[220px] flex flex-col items-center justify-center gap-2.5 text-xs text-muted-foreground px-4 text-center">
          <p>{error || "Không thể hiển thị hóa đơn PDF."}</p>
          <Button
            type="button"
            size="sm"
            variant="outline"
            onClick={() => setReloadTick((prev) => prev + 1)}
            className="h-8 gap-1.5 text-xs"
          >
            <RefreshCw className="h-3.5 w-3.5" />
            Thử lại
          </Button>
        </div>
      ) : (
        <PdfInlineViewer
          url={pdfUrl}
          title={`Hóa đơn PDF ${invoiceCode}`}
          fileName={fileName}
          onDownload={handleDownload}
          className="w-full h-[460px] sm:h-[520px] border-0 bg-white"
        />
      )}

      {pdfUrl && (
        <FilePreviewModal
          open={fullscreenOpen}
          onOpenChange={setFullscreenOpen}
          files={[
            {
              id: invoiceId,
              url: pdfUrl,
              title: `Hóa đơn ${invoiceCode}`,
              type: "pdf",
            },
          ]}
        />
      )}
    </div>
  );
}
