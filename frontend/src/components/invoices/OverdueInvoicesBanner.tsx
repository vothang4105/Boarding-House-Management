"use client";

import * as React from "react";
import Link from "next/link";
import { AlertTriangle, ArrowRight, CalendarClock, ChevronDown, ChevronUp } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { formatDateVN, formatVND } from "@/lib/formatters";
import type { OverdueInvoiceSummary } from "@/types/api";

interface OverdueInvoicesBannerProps {
  items: OverdueInvoiceSummary[];
  onFilterOverdue?: () => void;
  onSelectInvoice?: (invoiceId: string) => void;
}

export function OverdueInvoicesBanner({
  items,
  onFilterOverdue,
  onSelectInvoice,
}: OverdueInvoicesBannerProps) {
  const [expanded, setExpanded] = React.useState(false);

  if (!items || items.length === 0) {
    return null;
  }

  const totalDebt = items.reduce((sum, item) => sum + item.totalAmount, 0);
  const visibleItems = expanded ? items : items.slice(0, 3);
  const remainingCount = items.length - visibleItems.length;

  return (
    <section
      aria-label="Nhắc nhở hóa đơn quá hạn"
      className="rounded-xl border border-rose-300 bg-rose-50/80 dark:border-rose-900/70 dark:bg-rose-950/25 p-4 space-y-3"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2.5 min-w-0">
          <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-rose-500/15 text-rose-700 dark:text-rose-400 shrink-0">
            <AlertTriangle className="h-4 w-4" />
          </div>
          <div className="min-w-0 flex flex-wrap items-center gap-x-2.5 gap-y-0.5">
            <h2 className="text-sm font-bold text-foreground">
              {items.length} hóa đơn quá hạn thanh toán
            </h2>
            <span className="text-sm font-bold text-rose-700 dark:text-rose-400 tabular-nums">
              {formatVND(totalDebt)}
            </span>
          </div>
        </div>

        {onFilterOverdue ? (
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={onFilterOverdue}
            className="h-8 gap-1 text-xs bg-background"
          >
            Lọc quá hạn
            <ArrowRight className="h-3.5 w-3.5" />
          </Button>
        ) : (
          <Link href="/invoices?status=OVERDUE">
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="h-8 gap-1 text-xs bg-background"
            >
              Xem công nợ
              <ArrowRight className="h-3.5 w-3.5" />
            </Button>
          </Link>
        )}
      </div>

      <div className="space-y-2">
        {visibleItems.map((item) => (
          <div
            key={item.id}
            className="rounded-lg border border-border/80 bg-background/95 px-3 py-2.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2"
          >
            <div className="min-w-0 space-y-0.5">
              <div className="flex flex-wrap items-center gap-2">
                <span className="font-semibold text-sm text-foreground">
                  Phòng {item.roomNumber} · {item.buildingName}
                </span>
                <span className="font-mono text-xs text-muted-foreground">
                  {item.invoiceCode}
                </span>
                <Badge variant="destructive">Trễ {Math.max(1, item.overdueDays)} ngày</Badge>
              </div>

              <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 text-xs text-muted-foreground tabular-nums">
                <span>
                  {item.representativeTenantName} · {item.representativeTenantPhone}
                </span>
                <span className="inline-flex items-center gap-1">
                  <CalendarClock className="h-3.5 w-3.5" />
                  Hạn {formatDateVN(item.dueDate)}
                </span>
                <span className="font-semibold text-rose-700 dark:text-rose-400">
                  {formatVND(item.totalAmount)}
                </span>
              </div>
            </div>

            {onSelectInvoice && (
              <Button
                type="button"
                size="sm"
                variant="outline"
                onClick={() => onSelectInvoice(item.id)}
                className="min-h-[36px] text-xs gap-1 shrink-0 self-start sm:self-center"
              >
                Chi tiết
                <ArrowRight className="h-3.5 w-3.5" />
              </Button>
            )}
          </div>
        ))}
      </div>

      {items.length > 3 && (
        <div className="pt-0.5">
          <button
            type="button"
            onClick={() => setExpanded((prev) => !prev)}
            className="inline-flex items-center gap-1 text-xs font-medium text-primary hover:underline"
          >
            {expanded ? (
              <>
                <ChevronUp className="h-3.5 w-3.5" />
                Thu gọn
              </>
            ) : (
              <>
                <ChevronDown className="h-3.5 w-3.5" />
                Xem thêm {remainingCount} hóa đơn quá hạn
              </>
            )}
          </button>
        </div>
      )}
    </section>
  );
}
