"use client";

import * as React from "react";
import {
  ChevronLeft,
  ChevronRight,
  Download,
  ExternalLink,
  FileText,
  RotateCw,
  X,
  ZoomIn,
  ZoomOut,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { PdfInlineViewer } from "@/components/common/PdfInlineViewer";

export interface PreviewFileItem {
  id?: string;
  url: string;
  title?: string;
  type?: "image" | "pdf";
}

interface FilePreviewModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  files: PreviewFileItem[];
  initialIndex?: number;
}

function detectFileType(file: PreviewFileItem): "image" | "pdf" {
  if (file.type) return file.type;
  const cleanUrl = file.url.split("?")[0].toLowerCase();
  if (cleanUrl.endsWith(".pdf")) return "pdf";
  return "image";
}

export function FilePreviewModal({
  open,
  onOpenChange,
  files,
  initialIndex = 0,
}: FilePreviewModalProps) {
  const [currentIndex, setCurrentIndex] = React.useState(initialIndex);
  const [zoom, setZoom] = React.useState(1);
  const [rotation, setRotation] = React.useState(0);

  React.useEffect(() => {
    if (!open) return;
    const bounded = Math.min(Math.max(0, initialIndex), Math.max(0, files.length - 1));
    setCurrentIndex(bounded);
    setZoom(1);
    setRotation(0);
  }, [open, initialIndex, files.length]);

  const goPrev = React.useCallback(() => {
    setZoom(1);
    setRotation(0);
    setCurrentIndex((prev) => (prev > 0 ? prev - 1 : files.length - 1));
  }, [files.length]);

  const goNext = React.useCallback(() => {
    setZoom(1);
    setRotation(0);
    setCurrentIndex((prev) => (prev < files.length - 1 ? prev + 1 : 0));
  }, [files.length]);

  React.useEffect(() => {
    if (!open) return;
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onOpenChange(false);
      } else if (event.key === "ArrowLeft" && files.length > 1) {
        goPrev();
      } else if (event.key === "ArrowRight" && files.length > 1) {
        goNext();
      }
    };
    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [open, files.length, goPrev, goNext, onOpenChange]);

  if (!open || files.length === 0) return null;

  const currentFile = files[Math.min(currentIndex, files.length - 1)];
  const fileType = detectFileType(currentFile);
  const fileTitle = currentFile.title || (fileType === "pdf" ? "Tài liệu PDF" : `Ảnh ${currentIndex + 1}`);

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label={`Xem tệp: ${fileTitle}`}
      className="fixed inset-0 z-50 flex flex-col bg-black/85 backdrop-blur-sm text-white"
    >
      {/* Top Toolbar */}
      <header className="flex flex-wrap items-center justify-between gap-2 border-b border-white/10 bg-black/40 px-4 py-3 sm:px-6">
        <div className="flex items-center gap-3 min-w-0">
          {fileType === "pdf" && <FileText className="h-4 w-4 text-teal-300 shrink-0" />}
          <span className="text-sm font-semibold truncate">{fileTitle}</span>
          {files.length > 1 && (
            <span className="rounded-full bg-white/10 px-2.5 py-0.5 text-xs text-teal-100 tabular-nums shrink-0">
              {currentIndex + 1} / {files.length}
            </span>
          )}
        </div>

        <div className="flex items-center gap-1.5 sm:gap-2">
          {fileType === "image" && (
            <>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                aria-label="Thu nhỏ"
                onClick={() => setZoom((z) => Math.max(0.5, Number((z - 0.25).toFixed(2))))}
                className="h-9 w-9 text-white hover:bg-white/15 hover:text-white"
              >
                <ZoomOut className="h-4 w-4" />
              </Button>
              <span className="text-xs font-medium tabular-nums min-w-[44px] text-center text-teal-100 hidden sm:inline">
                {Math.round(zoom * 100)}%
              </span>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                aria-label="Phóng to"
                onClick={() => setZoom((z) => Math.min(2.5, Number((z + 0.25).toFixed(2))))}
                className="h-9 w-9 text-white hover:bg-white/15 hover:text-white"
              >
                <ZoomIn className="h-4 w-4" />
              </Button>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                aria-label="Xoay 90 độ"
                onClick={() => setRotation((r) => (r + 90) % 360)}
                className="h-9 w-9 text-white hover:bg-white/15 hover:text-white"
              >
                <RotateCw className="h-4 w-4" />
              </Button>
            </>
          )}

          <a
            href={currentFile.url}
            download
            className="inline-flex h-9 items-center gap-1.5 rounded-md bg-white/10 px-3 text-xs font-medium text-white hover:bg-white/20 transition-colors"
          >
            <Download className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">Tải xuống</span>
          </a>

          <a
            href={currentFile.url}
            target="_blank"
            rel="noopener noreferrer"
            className="inline-flex h-9 items-center gap-1.5 rounded-md bg-white/10 px-3 text-xs font-medium text-white hover:bg-white/20 transition-colors"
          >
            <ExternalLink className="h-3.5 w-3.5" />
            <span className="hidden sm:inline">Mở tab mới</span>
          </a>

          <Button
            type="button"
            variant="ghost"
            size="icon"
            aria-label="Đóng trình xem"
            onClick={() => onOpenChange(false)}
            className="h-9 w-9 text-white hover:bg-white/15 hover:text-white"
          >
            <X className="h-5 w-5" />
          </Button>
        </div>
      </header>

      {/* Main Preview Viewport */}
      <div className="relative flex-1 flex items-center justify-center overflow-auto p-4 sm:p-6">
        {files.length > 1 && (
          <button
            type="button"
            aria-label="Tệp trước"
            onClick={goPrev}
            className="absolute left-3 sm:left-5 z-20 flex h-11 w-11 items-center justify-center rounded-full bg-black/55 border border-white/15 text-white hover:bg-black/80 transition-colors"
          >
            <ChevronLeft className="h-5 w-5" />
          </button>
        )}

        {fileType === "pdf" ? (
          <div className="h-full w-full max-w-5xl min-h-[70vh] rounded-xl border border-white/15 overflow-hidden bg-white">
            <PdfInlineViewer
              url={currentFile.url}
              title={fileTitle}
              className="h-full w-full min-h-[70vh] border-0 bg-white"
            />
          </div>
        ) : (
          <div className="flex items-center justify-center max-w-full max-h-full overflow-auto">
            {/* eslint-disable-next-line @next/next/no-img-element */}
            <img
              src={currentFile.url}
              alt={fileTitle}
              style={{
                transform: `scale(${zoom}) rotate(${rotation}deg)`,
                transition: "transform 180ms ease-out",
              }}
              className="max-h-[75vh] max-w-[90vw] object-contain rounded-lg shadow-2xl select-none"
            />
          </div>
        )}

        {files.length > 1 && (
          <button
            type="button"
            aria-label="Tệp tiếp theo"
            onClick={goNext}
            className="absolute right-3 sm:right-5 z-20 flex h-11 w-11 items-center justify-center rounded-full bg-black/55 border border-white/15 text-white hover:bg-black/80 transition-colors"
          >
            <ChevronRight className="h-5 w-5" />
          </button>
        )}
      </div>

      {/* Bottom Thumbnail Strip (Image Gallery) */}
      {files.length > 1 && (
        <footer className="border-t border-white/10 bg-black/40 px-4 py-3 flex items-center justify-center gap-2 overflow-x-auto">
          {files.map((item, idx) => {
            const isSelected = idx === currentIndex;
            const itemType = detectFileType(item);
            return (
              <button
                key={item.id ?? `${item.url}-${idx}`}
                type="button"
                onClick={() => {
                  setCurrentIndex(idx);
                  setZoom(1);
                  setRotation(0);
                }}
                className={`relative h-14 w-20 shrink-0 rounded-lg overflow-hidden border-2 transition-all ${
                  isSelected ? "border-teal-400 scale-105" : "border-white/20 opacity-65 hover:opacity-100"
                }`}
              >
                {itemType === "pdf" ? (
                  <div className="h-full w-full flex flex-col items-center justify-center bg-slate-800 text-[10px] text-teal-200 gap-1">
                    <FileText className="h-4 w-4" />
                    <span>PDF</span>
                  </div>
                ) : (
                  /* eslint-disable-next-line @next/next/no-img-element */
                  <img
                    src={item.url}
                    alt={item.title || `Ảnh ${idx + 1}`}
                    className="h-full w-full object-cover"
                  />
                )}
              </button>
            );
          })}
        </footer>
      )}
    </div>
  );
}
