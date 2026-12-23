"use client";

import * as React from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { AlertTriangle, ArrowRight, BellRing, Check, Megaphone, Wrench } from "lucide-react";
import { Button } from "@/components/ui/button";
import { notificationsApi } from "@/lib/api-client";
import { formatDateTimeVN } from "@/lib/formatters";
import type { NotificationItem, TicketSummary } from "@/types/api";

interface StaffRemindersProps {
  mode: "staff";
  tickets: TicketSummary[];
}

interface TenantRemindersProps {
  mode: "tenant";
  notifications: NotificationItem[];
  onMarkedRead?: (notificationId: string) => void;
}

type OnScreenRemindersBannerProps = StaffRemindersProps | TenantRemindersProps;

export function OnScreenRemindersBanner(props: OnScreenRemindersBannerProps) {
  const router = useRouter();

  if (props.mode === "staff") {
    const newTickets = props.tickets.filter((t) => t.status === "NEW");
    if (newTickets.length === 0) return null;

    const urgentCount = newTickets.filter((t) => t.severity === "URGENT").length;
    const latest = newTickets[0];
    const isUrgent = urgentCount > 0;

    return (
      <section
        aria-label="Nhắc nhở sự cố cần xử lý"
        className={`rounded-xl border px-4 py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3 ${
          isUrgent
            ? "border-rose-200 bg-rose-50"
            : "border-amber-200 bg-amber-50"
        }`}
      >
        <div className="flex items-start gap-2.5 min-w-0">
          {isUrgent ? (
            <AlertTriangle className="h-5 w-5 text-rose-600 shrink-0 mt-0.5" />
          ) : (
            <Wrench className="h-5 w-5 text-amber-600 shrink-0 mt-0.5" />
          )}
          <div className="min-w-0 space-y-0.5 text-sm">
            <div className="font-bold text-foreground tabular-nums">
              {isUrgent
                ? `Có ${urgentCount} sự cố khẩn cấp và ${newTickets.length} phiếu mới chờ tiếp nhận`
                : `Có ${newTickets.length} phiếu sự cố mới chờ tiếp nhận`}
            </div>
            <div className="text-xs text-muted-foreground truncate">
              Mới nhất: {latest.ticketCode} · Phòng {latest.roomNumber} · {latest.title}
            </div>
          </div>
        </div>

        <Link href="/tickets" className="shrink-0 w-full sm:w-auto">
          <Button
            size="sm"
            variant={isUrgent ? "destructive" : "default"}
            className="w-full sm:w-auto min-h-[42px] gap-1.5"
          >
            <Wrench className="h-4 w-4" />
            Xử lý sự cố
            <ArrowRight className="h-4 w-4" />
          </Button>
        </Link>
      </section>
    );
  }

  const unreadNotifications = props.notifications.filter((n) => !n.isRead);
  const unreadSystemAnnouncements = unreadNotifications.filter((n) => n.type === "SYSTEM");
  const unreadTicketNotifications = unreadNotifications.filter((n) => n.type === "TICKET");

  if (unreadSystemAnnouncements.length === 0 && unreadTicketNotifications.length === 0) {
    return null;
  }

  const latestTicketNotification = unreadTicketNotifications[0] ?? null;

  const handleOpenTenantTickets = async () => {
    if (!latestTicketNotification) return;
    try {
      await notificationsApi.markAsRead(latestTicketNotification.id);
      props.onMarkedRead?.(latestTicketNotification.id);
    } catch {
      // Vẫn chuyển trang ngay cả khi gọi đánh dấu tạm lỗi
    }
    router.push("/my-tickets");
  };

  const handleAcknowledgeAnnouncement = async (notificationId: string) => {
    try {
      await notificationsApi.markAsRead(notificationId);
      props.onMarkedRead?.(notificationId);
    } catch {
      // Bỏ qua lỗi tạm thời
    }
  };

  return (
    <div className="space-y-3">
      {unreadSystemAnnouncements.slice(0, 3).map((announcement) => (
        <section
          key={announcement.id}
          aria-label="Thông báo chung từ Ban quản lý"
          className="rounded-xl border border-blue-200 bg-blue-50 px-4 py-3.5 flex flex-col sm:flex-row sm:items-start sm:justify-between gap-3"
        >
          <div className="flex items-start gap-2.5 min-w-0">
            <Megaphone className="h-5 w-5 text-blue-700 shrink-0 mt-0.5" />
            <div className="min-w-0 space-y-1 text-sm">
              <div className="font-bold text-foreground break-words">
                {announcement.title}
              </div>
              <p className="text-xs text-slate-700 whitespace-pre-line break-words leading-relaxed">
                {announcement.content}
              </p>
              <div className="text-[11px] text-muted-foreground tabular-nums">
                {formatDateTimeVN(announcement.createdAt)}
              </div>
            </div>
          </div>

          <Button
            type="button"
            size="sm"
            variant="outline"
            onClick={() => void handleAcknowledgeAnnouncement(announcement.id)}
            className="w-full sm:w-auto min-h-[40px] gap-1.5 shrink-0 bg-white"
          >
            <Check className="h-4 w-4 text-primary" />
            Đã xem
          </Button>
        </section>
      ))}

      {latestTicketNotification && (
        <section
          aria-label="Nhắc nhở phản hồi sự cố mới"
          className="rounded-xl border border-teal-200 bg-teal-50 px-4 py-3.5 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3"
        >
          <div className="flex items-start gap-2.5 min-w-0">
            <BellRing className="h-5 w-5 text-primary shrink-0 mt-0.5" />
            <div className="min-w-0 space-y-0.5 text-sm">
              <div className="font-bold text-foreground tabular-nums">
                {unreadTicketNotifications.length === 1
                  ? latestTicketNotification.title
                  : `Bạn có ${unreadTicketNotifications.length} cập nhật mới về sự cố đã báo`}
              </div>
              <div className="text-xs text-muted-foreground line-clamp-1">
                {latestTicketNotification.content}
              </div>
            </div>
          </div>

          <Button
            type="button"
            size="sm"
            onClick={() => void handleOpenTenantTickets()}
            className="w-full sm:w-auto min-h-[42px] gap-1.5 shrink-0"
          >
            <Wrench className="h-4 w-4" />
            Xem sự cố
            <ArrowRight className="h-4 w-4" />
          </Button>
        </section>
      )}
    </div>
  );
}
