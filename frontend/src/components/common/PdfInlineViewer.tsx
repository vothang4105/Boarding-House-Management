"use client";

import * as React from "react";
import { Download, ExternalLink, FileText, RefreshCw } from "lucide-react";
import { Button } from "@/components/ui/button";

interface PdfInlineViewerProps {
  url: string;
  title: string;
  fileName?: string;
  className?: string;
  onDownload?: () => void;
}

function detectMobileBrowser(): boolean {
  if (typeof window === "undefined") return false;
  const ua = window.navigator.userAgent || "";
  if (/Android|iPhone|iPad|iPod|IEMobile|Opera Mini|Mobile/i.test(ua)) {
    return true;
  }
  return window.matchMedia?.("(pointer: coarse) and (max-width: 1024px)")?.matches ?? false;
}

function subscribeMobileMedia(onStoreChange: () => void): () => void {
  if (typeof window === "undefined" || !window.matchMedia) {
    return () => {};
  }
  const mql = window.matchMedia("(pointer: coarse) and (max-width: 1024px)");
  mql.addEventListener("change", onStoreChange);
  return () => mql.removeEventListener("change", onStoreChange);
}

function isExternalHttpUrl(url: string): boolean {
  return /^https?:\/\//i.test(url);
}

/**
 * Trình nhúng xem trực tiếp PDF tương thích cả Desktop lẫn Mobile (Android Chrome & iOS Safari):
 * - Desktop: nhúng trực tiếp PDF qua <iframe>.
 * - Mobile với URL HTTPS (Signed URL Supabase): nhúng qua Google Docs Viewer để hiển thị đủ trang,
 *   cuộn dọc và phóng to mượt mà, kèm tùy chọn mở trực tiếp bằng trình xem gốc của điện thoại.
 * - Mobile với blob URL (Hóa đơn PDF tạo động): hiển thị nút mở trực tiếp trình xem PDF gốc và tải xuống
 *   vì trình duyệt di động không hỗ trợ hiển thị blob PDF bên trong <iframe>.
 */
export function PdfInlineViewer({
  url,
  title,
  fileName,
  className = "w-full h-[460px] sm:h-[520px] border-0 bg-white",
  onDownload,
}: PdfInlineViewerProps) {
  const isMobile = React.useSyncExternalStore(
    subscribeMobileMedia,
    detectMobileBrowser,
    () => false
  );
  const [viewerState, setViewerState] = React.useState<{
    url: string;
    useDirectEmbed: boolean;
    reloadNonce: number;
  }>({
    url,
    useDirectEmbed: false,
    reloadNonce: 0,
  });

  const useDirectEmbed = viewerState.url === url ? viewerState.useDirectEmbed : false;
  const reloadNonce = viewerState.url === url ? viewerState.reloadNonce : 0;

  const isHttp = isExternalHttpUrl(url);
  const useGoogleViewer = isMobile && isHttp && !useDirectEmbed;
  const effectiveSrc = useGoogleViewer
    ? `https://docs.google.com/gview?embedded=true&url=${encodeURIComponent(url)}`
    : url;

  const handleDownloadClick = () => {
    if (onDownload) {
      onDownload();
      return;
    }
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.target = "_blank";
    anchor.rel = "noopener noreferrer";
    if (fileName) {
      anchor.download = fileName;
    }
    document.body.appendChild(anchor);
    anchor.click();
    document.body.removeChild(anchor);
  };

  if (isMobile && !isHttp) {
    return (
      <div className="flex flex-col items-center justify-center gap-3 px-5 py-10 text-center bg-muted/15">
        <div className="flex h-12 w-12 items-center justify-center rounded-2xl bg-primary/10 text-primary">
          <FileText className="h-6 w-6" />
        </div>
        <div className="space-y-1 max-w-xs">
          <p className="text-sm font-semibold text-foreground">{title}</p>
          <p className="text-xs text-muted-foreground">
            Chạm nút bên dưới để xem toàn bộ trang PDF bằng trình đọc trên điện thoại.
          </p>
        </div>
        <div className="flex flex-wrap items-center justify-center gap-2 pt-1">
          <Button
            type="button"
            onClick={() => window.open(url, "_blank", "noopener,noreferrer")}
            className="min-h-[44px] gap-1.5"
          >
            <ExternalLink className="h-4 w-4" />
            Mở xem PDF
          </Button>
          <Button
            type="button"
            variant="outline"
            onClick={handleDownloadClick}
            className="min-h-[44px] gap-1.5"
          >
            <Download className="h-4 w-4" />
            Tải xuống
          </Button>
        </div>
      </div>
    );
  }

  return (
    <div className="w-full bg-white">
      {isMobile && isHttp && (
        <div className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 bg-muted/25 border-b border-border text-xs">
          <div className="flex items-center gap-1.5">
            <Button
              type="button"
              size="sm"
              variant="outline"
              onClick={() =>
                setViewerState({
                  url,
                  useDirectEmbed,
                  reloadNonce: reloadNonce + 1,
                })
              }
              className="h-8 gap-1 text-xs"
            >
              <RefreshCw className="h-3.5 w-3.5" />
              Tải lại khung xem
            </Button>
            <Button
              type="button"
              size="sm"
              variant="ghost"
              onClick={() =>
                setViewerState({
                  url,
                  useDirectEmbed: !useDirectEmbed,
                  reloadNonce,
                })
              }
              className="h-8 text-xs text-muted-foreground"
            >
              {useDirectEmbed ? "Dùng trình xem di động" : "Dùng trình xem gốc"}
            </Button>
          </div>
          <a
            href={url}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex h-8 items-center gap-1 rounded-md bg-primary px-2.5 text-xs font-medium text-primary-foreground hover:bg-primary/90"
          >
            <ExternalLink className="h-3.5 w-3.5" />
            Mở toàn màn hình
          </a>
        </div>
      )}
      <iframe
        key={`${effectiveSrc}-${reloadNonce}`}
        src={effectiveSrc}
        title={title}
        className={className}
      />
    </div>
  );
}
