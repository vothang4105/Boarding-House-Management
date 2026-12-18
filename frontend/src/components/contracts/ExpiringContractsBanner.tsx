"use client";

import * as React from "react";
import Link from "next/link";
import { ArrowRight, BellRing, CalendarClock, ChevronDown, ChevronUp } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import type { ExpiringContractSummary } from "@/types/api";

interface ExpiringContractsBannerProps {
  items: ExpiringContractSummary[];
  mode: "staff" | "tenant";
  onSelectContract?: (contractId: string) => void;
}

function formatDateVN(isoDate: string): string {
  const parts = isoDate.split("-");
  if (parts.length !== 3) return isoDate;
  return `${parts[2]}/${parts[1]}/${parts[0]}`;
}

export function ExpiringContractsBanner({
  items,
  mode,
  onSelectContract,
}: ExpiringContractsBannerProps) {
  const [expanded, setExpanded] = React.useState(false);

  if (!items || items.length === 0) {
    return null;
  }

  const hasUrgent = items.some((item) => item.daysRemaining <= 7);
  const visibleItems = expanded ? items : items.slice(0, 3);
  const remainingCount = items.length - visibleItems.length;

  return (
    <section
      aria-label="Nhắc nhở hợp đồng sắp hết hạn"
      className={`rounded-xl border p-4 space-y-3 ${
        hasUrgent
          ? "border-rose-300 bg-rose-50/75 dark:border-rose-900/70 dark:bg-rose-950/25"
          : "border-amber-300 bg-amber-50/80 dark:border-amber-800/70 dark:bg-amber-950/25"
      }`}
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="flex items-center gap-2">
          <div
            className={`flex h-8 w-8 items-center justify-center rounded-lg shrink-0 ${
              hasUrgent
                ? "bg-rose-500/15 text-rose-700 dark:text-rose-400"
                : "bg-amber-500/15 text-amber-700 dark:text-amber-400"
            }`}
          >
            <BellRing className="h-4 w-4" />
          </div>
          <h2 className="text-sm font-bold text-foreground">
            {mode === "staff"
              ? `${items.length} hợp đồng sắp hết hạn`
              : "Hợp đồng của bạn sắp hết hạn"}
          </h2>
        </div>

        {!onSelectContract && (
          <Link href={mode === "staff" ? "/contracts" : "/my-contracts"}>
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="h-8 gap-1 text-xs bg-background"
            >
              {mode === "staff" ? "Mở Hợp đồng" : "Xem hợp đồng"}
              <ArrowRight className="h-3.5 w-3.5" />
            </Button>
          </Link>
        )}
      </div>

      <div className="space-y-2">
        {visibleItems.map((item) => {
          const isUrgent = item.daysRemaining <= 7;
          const remainingLabel =
            item.daysRemaining === 0 ? "Hết hạn hôm nay" : `Còn ${item.daysRemaining} ngày`;

          return (
            <div
              key={item.contractId}
              className="rounded-lg border border-border/80 bg-background/95 px-3 py-2.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2"
            >
              <div className="min-w-0 space-y-0.5">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="font-semibold text-sm text-foreground">
                    Phòng {item.roomNumber} · {item.buildingName}
                  </span>
                  <span className="font-mono text-xs text-muted-foreground">
                    {item.contractCode}
                  </span>
                  <Badge variant={isUrgent ? "destructive" : "warning"}>{remainingLabel}</Badge>
                </div>

                <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 text-xs text-muted-foreground tabular-nums">
                  {mode === "staff" && (
                    <span>
                      {item.representativeName} · {item.representativePhone}
                    </span>
                  )}
                  <span className="inline-flex items-center gap-1">
                    <CalendarClock className="h-3.5 w-3.5" />
                    Hết hạn {formatDateVN(item.endDate)}
                  </span>
                </div>
              </div>

              {onSelectContract && (
                <Button
                  type="button"
                  size="sm"
                  variant={isUrgent ? "default" : "outline"}
                  onClick={() => onSelectContract(item.contractId)}
                  className="min-h-[36px] text-xs gap-1 shrink-0 self-start sm:self-center"
                >
                  {mode === "staff" ? "Xem & Gia hạn" : "Xem chi tiết"}
                  <ArrowRight className="h-3.5 w-3.5" />
                </Button>
              )}
            </div>
          );
        })}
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
                Xem thêm {remainingCount} hợp đồng khác
              </>
            )}
          </button>
        </div>
      )}
    </section>
  );
}
