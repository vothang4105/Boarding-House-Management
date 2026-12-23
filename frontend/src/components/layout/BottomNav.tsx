"use client";

import * as React from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  BarChart3,
  BedDouble,
  FileText,
  Home,
  LayoutGrid,
  LogIn,
  Receipt,
  ShieldCheck,
  Wrench,
} from "lucide-react";
import { cn } from "@/lib/utils";
import { useAuth } from "@/providers/AuthProvider";

interface NavItem {
  label: string;
  href: string;
  icon: React.ComponentType<{ className?: string }>;
}

const staffBottomItems: NavItem[] = [
  { label: "Tổng quan", href: "/dashboard", icon: BarChart3 },
  { label: "Phòng", href: "/room-grid", icon: LayoutGrid },
  { label: "Hóa đơn", href: "/invoices", icon: Receipt },
  { label: "Sự cố", href: "/tickets", icon: Wrench },
];

const tenantBottomItems: NavItem[] = [
  { label: "Cư dân", href: "/portal", icon: ShieldCheck },
  { label: "Hóa đơn", href: "/my-invoices", icon: Receipt },
  { label: "Hợp đồng", href: "/my-contracts", icon: FileText },
  { label: "Sự cố", href: "/my-tickets", icon: Wrench },
];

const guestBottomItems: NavItem[] = [
  { label: "Trang chủ", href: "/", icon: Home },
  { label: "Phòng trống", href: "/rooms", icon: BedDouble },
  { label: "Đăng nhập", href: "/login", icon: LogIn },
];

export function BottomNav() {
  const pathname = usePathname();
  const { user } = useAuth();

  const items = React.useMemo(() => {
    if (user?.role === "OWNER" || user?.role === "MANAGER") {
      return staffBottomItems;
    }
    if (user?.role === "TENANT") {
      return tenantBottomItems;
    }
    return guestBottomItems;
  }, [user?.role]);

  return (
    <nav
      aria-label="Điều hướng di động"
      className="fixed bottom-0 left-0 right-0 z-40 border-t border-border bg-card/95 backdrop-blur-md md:hidden pb-[env(safe-area-inset-bottom)]"
    >
      <div
        className={cn(
          "grid h-16 max-w-lg mx-auto px-1",
          items.length === 3 ? "grid-cols-3" : "grid-cols-4"
        )}
      >
        {items.map((item) => {
          const Icon = item.icon;
          const isActive = pathname === item.href;

          return (
            <Link
              key={item.href}
              href={item.href}
              className={cn(
                "inline-flex flex-col items-center justify-center min-h-[44px] min-w-[44px] py-1 text-xs font-medium transition-colors select-none",
                isActive
                  ? "text-primary font-semibold"
                  : "text-muted-foreground hover:text-foreground"
              )}
            >
              <div
                className={cn(
                  "flex items-center justify-center w-8 h-8 rounded-full mb-0.5 transition-all",
                  isActive ? "bg-primary/12 text-primary" : "text-muted-foreground"
                )}
              >
                <Icon className="w-5 h-5" />
              </div>
              <span className="truncate max-w-[74px] text-[11px] leading-tight">
                {item.label}
              </span>
            </Link>
          );
        })}
      </div>
    </nav>
  );
}
