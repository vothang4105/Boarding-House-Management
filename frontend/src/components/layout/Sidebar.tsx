"use client";

import * as React from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  LayoutDashboard,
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
  ChevronDown,
} from "lucide-react";
import { cn } from "@/lib/utils";
import { useAuth } from "@/providers/AuthProvider";

export interface SidebarItem {
  label: string;
  href: string;
  icon: React.ComponentType<{ className?: string }>;
  ownerOnly?: boolean;
  matchPaths?: string[];
}

export interface SidebarAccordionGroup {
  type: "group";
  id: string;
  label: string;
  icon: React.ComponentType<{ className?: string }>;
  children: SidebarItem[];
}

export interface SidebarDirectLink extends SidebarItem {
  type: "link";
}

export type SidebarEntry = SidebarDirectLink | SidebarAccordionGroup;

export interface SidebarSection {
  id: string;
  title: string;
  ownerOnly?: boolean;
  entries: SidebarEntry[];
}

const adminNavSections: SidebarSection[] = [
  {
    id: "overview",
    title: "Tổng quan",
    entries: [
      { type: "link", label: "Bảng điều khiển", href: "/dashboard", icon: BarChart3 },
      { type: "link", label: "Báo cáo", href: "/reports", icon: TrendingUp },
    ],
  },
  {
    id: "management",
    title: "Quản lý",
    entries: [
      {
        type: "group",
        id: "property",
        label: "Nhà & Phòng",
        icon: Building2,
        children: [
          {
            label: "Phòng trọ",
            href: "/room-grid",
            icon: BedDouble,
            matchPaths: ["/room-grid", "/manage-rooms"],
          },
          { label: "Dãy trọ", href: "/buildings", icon: Building2 },
        ],
      },
      {
        type: "group",
        id: "leasing",
        label: "Khách thuê & Hợp đồng",
        icon: FileText,
        children: [
          { label: "Hợp đồng", href: "/contracts", icon: FileText },
          { label: "Khách thuê", href: "/tenants", icon: UserRound },
        ],
      },
    ],
  },
  {
    id: "operations",
    title: "Vận hành",
    entries: [
      { type: "link", label: "Ghi điện nước", href: "/electricity", icon: Zap },
      { type: "link", label: "Hóa đơn", href: "/invoices", icon: Receipt },
      { type: "link", label: "Sự cố", href: "/tickets", icon: Wrench },
    ],
  },
  {
    id: "system",
    title: "Hệ thống",
    ownerOnly: true,
    entries: [
      {
        type: "link",
        label: "Quản lý tài khoản",
        href: "/managers",
        icon: Users,
        ownerOnly: true,
      },
    ],
  },
];

// Giữ nguyên 100% UI hiện tại cho Khách thuê & Khách vãng lai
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

function isItemActive(item: SidebarItem, pathname: string): boolean {
  if (item.matchPaths && item.matchPaths.includes(pathname)) {
    return true;
  }
  return pathname === item.href;
}

export function getNavigationItemsForRole(role?: string): SidebarItem[] {
  if (role === "TENANT") {
    return tenantNavItems;
  }
  if (role === "OWNER" || role === "MANAGER") {
    const items: SidebarItem[] = [];
    for (const section of adminNavSections) {
      if (section.ownerOnly && role !== "OWNER") continue;
      for (const entry of section.entries) {
        if (entry.type === "link") {
          if (!entry.ownerOnly || role === "OWNER") items.push(entry);
        } else {
          for (const child of entry.children) {
            if (!child.ownerOnly || role === "OWNER") items.push(child);
          }
        }
      }
    }
    return items;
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

interface SidebarNavListProps {
  role?: string;
  pathname: string;
  onNavigate?: () => void;
  mobile?: boolean;
}

export function SidebarNavList({
  role,
  pathname,
  onNavigate,
  mobile = false,
}: SidebarNavListProps) {
  const isStaff = role === "OWNER" || role === "MANAGER";

  const [openGroups, setOpenGroups] = React.useState<Record<string, boolean>>(() => {
    const initial: Record<string, boolean> = {};
    for (const section of adminNavSections) {
      for (const entry of section.entries) {
        if (entry.type === "group") {
          initial[entry.id] = entry.children.some((c) => isItemActive(c, pathname));
        }
      }
    }
    return initial;
  });

  // Tự động mở nhóm chứa trang hiện tại khi chuyển route
  React.useEffect(() => {
    if (!isStaff) return;
    setOpenGroups((prev) => {
      let changed = false;
      const next = { ...prev };
      for (const section of adminNavSections) {
        for (const entry of section.entries) {
          if (
            entry.type === "group" &&
            entry.children.some((c) => isItemActive(c, pathname)) &&
            !prev[entry.id]
          ) {
            next[entry.id] = true;
            changed = true;
          }
        }
      }
      return changed ? next : prev;
    });
  }, [pathname, isStaff]);

  const toggleGroup = (groupId: string) => {
    setOpenGroups((prev) => ({ ...prev, [groupId]: !prev[groupId] }));
  };

  // Khách thuê & Khách vãng lai: giữ nguyên 100% danh sách phẳng hiện tại
  if (!isStaff) {
    const items = role === "TENANT" ? tenantNavItems : guestNavItems;
    return (
      <nav className={mobile ? "space-y-1" : "space-y-0.5"}>
        <div
          className={cn(
            "px-3 text-[10px] font-semibold uppercase tracking-wider text-teal-200/60",
            mobile ? "pb-2" : "pb-1.5"
          )}
        >
          {role === "TENANT" ? "Cổng Cư Dân" : "Menu Vận Hành"}
        </div>
        {items.map((item) => {
          const Icon = item.icon;
          const isActive = isItemActive(item, pathname);

          return (
            <Link
              key={item.href}
              href={item.href}
              onClick={onNavigate}
              className={cn(
                "flex items-center gap-3 px-3 rounded-lg text-sm font-medium transition-all group",
                mobile ? "py-2.5 min-h-[44px]" : "py-2",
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
    );
  }

  // Chủ trọ & Quản lý dãy: 4 cụm TỔNG QUAN · QUẢN LÝ · VẬN HÀNH · HỆ THỐNG
  const visibleSections = adminNavSections.filter(
    (section) => !section.ownerOnly || role === "OWNER"
  );

  return (
    <nav className="space-y-2.5" aria-label="Điều hướng vận hành">
      {visibleSections.map((section, sectionIdx) => (
        <div
          key={section.id}
          className={cn(sectionIdx > 0 && "pt-2.5 border-t border-white/10")}
        >
          <div className="px-3 pb-1.5 text-[10px] font-semibold uppercase tracking-wider text-teal-200/60">
            {section.title}
          </div>

          <div className={mobile ? "space-y-1" : "space-y-0.5"}>
            {section.entries.map((entry) => {
              if (entry.type === "link") {
                if (entry.ownerOnly && role !== "OWNER") return null;
                const Icon = entry.icon;
                const active = isItemActive(entry, pathname);

                return (
                  <Link
                    key={entry.href}
                    href={entry.href}
                    onClick={onNavigate}
                    className={cn(
                      "flex items-center rounded-lg font-medium transition-all group",
                      mobile ? "gap-3 px-3 py-2.5 min-h-[44px] text-sm" : "gap-2.5 px-2.5 py-2 text-[13px]",
                      active
                        ? "bg-primary text-primary-foreground shadow-sm"
                        : "text-teal-100/80 hover:bg-white/10 hover:text-white"
                    )}
                  >
                    <Icon
                      className={cn(
                        "w-4 h-4 shrink-0 transition-colors",
                        active
                          ? "text-primary-foreground"
                          : "text-teal-300/75 group-hover:text-white"
                      )}
                    />
                    <span className="truncate">{entry.label}</span>
                  </Link>
                );
              }

              // Accordion Group (Nhà & Phòng / Khách thuê & Hợp đồng)
              const GroupIcon = entry.icon;
              const isOpen = !!openGroups[entry.id];
              const hasActiveChild = entry.children.some((c) => isItemActive(c, pathname));
              const collapsedWithActiveChild = hasActiveChild && !isOpen;

              return (
                <div key={entry.id} className="space-y-0.5">
                  <button
                    type="button"
                    aria-expanded={isOpen}
                    onClick={() => toggleGroup(entry.id)}
                    className={cn(
                      "w-full flex items-center justify-between gap-1.5 rounded-lg font-medium transition-all group text-left",
                      mobile ? "px-3 py-2.5 min-h-[44px] text-sm" : "px-2.5 py-2 text-[13px]",
                      collapsedWithActiveChild
                        ? "bg-primary/35 text-white ring-1 ring-teal-400/35"
                        : hasActiveChild
                        ? "text-white hover:bg-white/10"
                        : "text-teal-100/85 hover:bg-white/10 hover:text-white"
                    )}
                  >
                    <span className="flex items-center gap-2.5 min-w-0">
                      <GroupIcon
                        className={cn(
                          "w-4 h-4 shrink-0 transition-colors",
                          hasActiveChild
                            ? "text-teal-300"
                            : "text-teal-300/75 group-hover:text-white"
                        )}
                      />
                      <span className="truncate">{entry.label}</span>
                    </span>
                    <span className="flex items-center gap-1.5 shrink-0">
                      {collapsedWithActiveChild && (
                        <span
                          aria-hidden="true"
                          className="h-1.5 w-1.5 rounded-full bg-teal-300"
                        />
                      )}
                      <ChevronDown
                        className={cn(
                          "w-3.5 h-3.5 text-teal-200/70 transition-transform duration-200",
                          isOpen && "rotate-180"
                        )}
                      />
                    </span>
                  </button>

                  <div
                    className={cn(
                      "grid transition-[grid-template-rows] duration-200 ease-out",
                      isOpen ? "grid-rows-[1fr]" : "grid-rows-[0fr]"
                    )}
                  >
                    <div className="overflow-hidden">
                      <div className="ml-4 pl-2.5 my-0.5 space-y-0.5 border-l border-white/15">
                        {entry.children.map((child) => {
                          const ChildIcon = child.icon;
                          const childActive = isItemActive(child, pathname);
                          return (
                            <Link
                              key={child.href}
                              href={child.href}
                              onClick={onNavigate}
                              className={cn(
                                "flex items-center gap-2.5 px-2.5 rounded-md text-[13px] font-medium transition-all group",
                                mobile ? "py-2 min-h-[42px]" : "py-1.5",
                                childActive
                                  ? "bg-primary text-primary-foreground shadow-sm"
                                  : "text-teal-100/75 hover:bg-white/10 hover:text-white"
                              )}
                            >
                              <ChildIcon
                                className={cn(
                                  "w-3.5 h-3.5 shrink-0 transition-colors",
                                  childActive
                                    ? "text-primary-foreground"
                                    : "text-teal-300/70 group-hover:text-white"
                                )}
                              />
                              <span className="truncate">{child.label}</span>
                            </Link>
                          );
                        })}
                      </div>
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      ))}
    </nav>
  );
}

export function Sidebar() {
  const pathname = usePathname();
  const { user, isAuthenticated, logout } = useAuth();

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
        <SidebarNavList role={user?.role} pathname={pathname} />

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
