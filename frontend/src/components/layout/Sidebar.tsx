"use client";

import * as React from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  LayoutDashboard,
  LayoutGrid,
  Building2,
  BedDouble,
  FileText,
  Receipt,
  Zap,
  Wrench,
  BarChart3,
  LogOut,
  ShieldCheck,
  TrendingUp,
  UserRound,
  Users,
} from "lucide-react";
import { cn } from "@/lib/utils";
import { useAuth } from "@/providers/AuthProvider";

export interface SidebarItem {
  label: string;
  href: string;
  icon: React.ComponentType<{ className?: string }>;
  ownerOnly?: boolean;
}

const adminNavItems: SidebarItem[] = [
  { label: "Bảng điều khiển", href: "/dashboard", icon: BarChart3 },
  { label: "Sơ đồ phòng", href: "/room-grid", icon: LayoutGrid },
  { label: "Dãy trọ", href: "/buildings", icon: Building2 },
  { label: "Quản lý phòng", href: "/manage-rooms", icon: BedDouble },
  { label: "Khách thuê", href: "/tenants", icon: UserRound },
  { label: "Hợp đồng", href: "/contracts", icon: FileText },
  { label: "Quản lý tài khoản", href: "/managers", icon: Users, ownerOnly: true },
  { label: "Ghi điện nước", href: "/electricity", icon: Zap },
  { label: "Hóa đơn & QR SePay", href: "/invoices", icon: Receipt },
  { label: "Sự cố & Sửa chữa", href: "/tickets", icon: Wrench },
  { label: "Báo cáo & Thống kê", href: "/reports", icon: TrendingUp },
];

const tenantNavItems: SidebarItem[] = [
  { label: "Cổng cư dân", href: "/portal", icon: ShieldCheck },
  { label: "Hóa đơn của tôi", href: "/my-invoices", icon: Receipt },
  { label: "Hợp đồng của tôi", href: "/my-contracts", icon: FileText },
  { label: "Báo cáo sự cố", href: "/my-tickets", icon: Wrench },
  { label: "Danh sách phòng trống", href: "/rooms", icon: BedDouble },
  { label: "Trang chủ", href: "/", icon: LayoutDashboard },
];

const guestNavItems: SidebarItem[] = [
  { label: "Trang chủ", href: "/", icon: LayoutDashboard },
  { label: "Danh sách phòng trống", href: "/rooms", icon: BedDouble },
];

export function getNavigationItemsForRole(role?: string): SidebarItem[] {
  if (role === "TENANT") {
    return tenantNavItems;
  }
  if (role === "OWNER" || role === "MANAGER") {
    return adminNavItems.filter((item) => !item.ownerOnly || role === "OWNER");
  }
  return guestNavItems;
}

export function getInitials(fullName?: string): string {
  if (!fullName) return "MB";
  const parts = fullName.trim().split(/\s+/);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

export function getRoleLabel(role?: string): string {
  switch (role) {
    case "OWNER":
      return "Chủ trọ";
    case "MANAGER":
      return "Quản lý dãy";
    case "TENANT":
      return "Khách thuê";
    default:
      return "Khách";
  }
}

export function Sidebar() {
  const pathname = usePathname();
  const { user, isAuthenticated, logout } = useAuth();

  const navItems = React.useMemo(
    () => getNavigationItemsForRole(user?.role),
    [user?.role]
  );

  return (
    <aside
      className="hidden md:flex md:w-64 md:flex-col md:fixed md:inset-y-0 z-30 border-r border-teal-950/60 text-teal-50"
      style={{ backgroundColor: "var(--sidebar)" }}
    >
      {/* Brand Header */}
      <div className="flex items-center h-14 px-5 border-b border-white/10 gap-3 shrink-0">
        <div className="flex items-center justify-center w-8 h-8 rounded-lg bg-primary text-primary-foreground font-bold text-xs shadow-sm">
          MB
        </div>
        <div className="flex flex-col">
          <span className="font-bold text-sm tracking-tight text-white">
            Nhà Trọ Chị Lan
          </span>
          <span className="text-[11px] text-teal-200/75 leading-none">
            Quản lý nhà trọ mini
          </span>
        </div>
      </div>

      {/* Nav Menu */}
      <div className="flex-1 flex flex-col justify-between overflow-y-auto px-3 py-3">
        <nav className="space-y-0.5">
          <div className="px-3 pb-1.5 text-[10px] font-semibold uppercase tracking-wider text-teal-200/60">
            {user?.role === "TENANT" ? "Cổng Cư Dân" : "Menu Vận Hành"}
          </div>
          {navItems.map((item) => {
            const Icon = item.icon;
            const isActive = pathname === item.href;

            return (
              <Link
                key={item.href}
                href={item.href}
                className={cn(
                  "flex items-center gap-3 px-3 py-2 rounded-lg text-sm font-medium transition-all group",
                  isActive
                    ? "bg-primary text-primary-foreground shadow-sm"
                    : "text-teal-100/80 hover:bg-white/10 hover:text-white"
                )}
              >
                <Icon
                  className={cn(
                    "w-4 h-4 shrink-0 transition-colors",
                    isActive
                      ? "text-primary-foreground"
                      : "text-teal-300/75 group-hover:text-white"
                  )}
                />
                <span className="truncate">{item.label}</span>
              </Link>
            );
          })}
        </nav>

        {/* Footer Profile / Logout */}
        <div className="pt-3 border-t border-white/10 mt-3 shrink-0">
          <Link
            href={isAuthenticated ? "/profile" : "/login"}
            className="flex items-center gap-3 px-3 py-2 rounded-lg bg-white/[0.06] hover:bg-white/[0.12] transition-colors mb-1.5"
          >
            <div className="w-8 h-8 rounded-full bg-primary/30 text-teal-100 flex items-center justify-center font-semibold text-xs shrink-0">
              {getInitials(user?.fullName)}
            </div>
            <div className="flex-1 min-w-0">
              <p className="text-xs font-medium text-white truncate">
                {user ? user.fullName : "Chưa đăng nhập"}
              </p>
              <p className="text-[11px] text-teal-200/75 truncate">
                {user ? getRoleLabel(user.role) : "Khách vãng lai"}
              </p>
            </div>
          </Link>

          {isAuthenticated ? (
            <button
              type="button"
              onClick={() => void logout("manual")}
              className="w-full flex items-center gap-3 px-3 py-2 rounded-lg text-xs font-medium text-teal-100/80 hover:text-rose-200 hover:bg-rose-500/20 transition-colors min-h-[38px]"
            >
              <LogOut className="w-4 h-4 shrink-0" />
              <span>Đăng xuất</span>
            </button>
          ) : (
            <Link
              href="/login"
              className="flex items-center gap-3 px-3 py-2.5 rounded-lg text-xs font-medium text-teal-100/80 hover:text-white hover:bg-white/10 transition-colors min-h-[40px]"
            >
              <LogOut className="w-4 h-4" />
              <span>Đăng nhập</span>
            </Link>
          )}
        </div>
      </div>
    </aside>
  );
}
