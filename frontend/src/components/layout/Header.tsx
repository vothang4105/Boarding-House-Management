"use client";

import * as React from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { LogOut, Menu, Wifi, WifiOff } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { NotificationBell } from "@/components/notifications/NotificationBell";
import {
  getInitials,
  getNavigationItemsForRole,
  getRoleLabel,
} from "@/components/layout/Sidebar";
import { cn } from "@/lib/utils";
import { useAuth } from "@/providers/AuthProvider";

interface HeaderProps {
  title?: string;
}

export function Header({ title = "Hệ thống Quản lý Nhà trọ" }: HeaderProps) {
  const pathname = usePathname();
  const { user, isAuthenticated, logout } = useAuth();
  const [isOnline, setIsOnline] = React.useState(true);
  const [mobileMenuOpen, setMobileMenuOpen] = React.useState(false);

  const navItems = React.useMemo(
    () => getNavigationItemsForRole(user?.role),
    [user?.role]
  );

  React.useEffect(() => {
    setIsOnline(navigator.onLine);
    const handleOnline = () => setIsOnline(true);
    const handleOffline = () => setIsOnline(false);

    window.addEventListener("online", handleOnline);
    window.addEventListener("offline", handleOffline);
    return () => {
      window.removeEventListener("online", handleOnline);
      window.removeEventListener("offline", handleOffline);
    };
  }, []);

  React.useEffect(() => {
    setMobileMenuOpen(false);
  }, [pathname]);

  return (
    <>
      <header className="sticky top-0 z-30 flex h-16 w-full items-center justify-between gap-2 border-b border-border bg-card/95 px-3 backdrop-blur-md sm:px-6">
        {/* Left: Mobile Drawer Trigger + Title */}
        <div className="flex items-center gap-2 min-w-0">
          <button
            type="button"
            onClick={() => setMobileMenuOpen(true)}
            aria-label="Mở menu điều hướng"
            className="flex md:hidden h-11 w-11 shrink-0 items-center justify-center rounded-lg text-foreground hover:bg-muted transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
          >
            <Menu className="h-5 w-5" />
          </button>

          <div className="flex items-center gap-2 min-w-0 md:hidden">
            <span className="font-bold text-sm tracking-tight text-foreground truncate max-w-[140px] sm:max-w-[260px]">
              {title}
            </span>
          </div>

          <div className="hidden md:flex md:items-center min-w-0">
            <h1 className="text-base font-semibold text-foreground tracking-tight truncate">
              {title}
            </h1>
          </div>
        </div>

        {/* Right: Network Status, Notifications & Quick Actions */}
        <div className="flex items-center gap-1.5 sm:gap-2 shrink-0">
          <div className="flex items-center">
            {isOnline ? (
              <Badge
                variant="outline"
                className="gap-1 border-emerald-200 text-emerald-700 bg-emerald-50 text-[11px] py-0.5 px-2"
              >
                <Wifi className="h-3 w-3 text-emerald-600" />
                <span className="hidden sm:inline">Trực tuyến</span>
              </Badge>
            ) : (
              <Badge
                variant="warning"
                className="gap-1 text-[11px] py-0.5 px-2 animate-pulse"
              >
                <WifiOff className="h-3 w-3" />
                <span className="hidden xs:inline sm:inline">Ngoại tuyến</span>
              </Badge>
            )}
          </div>

          {isAuthenticated && <NotificationBell />}

          {isAuthenticated ? (
            <div className="flex items-center gap-0.5 md:hidden">
              <Link
                href="/profile"
                className="flex h-11 w-11 items-center justify-center rounded-lg"
                aria-label="Hồ sơ cá nhân"
              >
                <div className="flex h-8 w-8 items-center justify-center rounded-full bg-primary/10 text-primary text-xs font-semibold">
                  {getInitials(user?.fullName)}
                </div>
              </Link>
            </div>
          ) : (
            <Link
              href="/login"
              className="inline-flex md:hidden items-center justify-center rounded-lg border border-border px-3 min-h-[40px] text-xs font-medium text-foreground hover:bg-muted"
            >
              Đăng nhập
            </Link>
          )}
        </div>
      </header>

      {/* Mobile Navigation Drawer (< 768px) */}
      <Sheet open={mobileMenuOpen} onOpenChange={setMobileMenuOpen}>
        <SheetContent
          side="left"
          className="w-[280px] max-w-[85vw] p-0 border-r border-teal-950/60 text-teal-50 flex flex-col"
          style={{ backgroundColor: "var(--sidebar)" }}
        >
          <SheetHeader className="sr-only">
            <SheetTitle>Menu điều hướng</SheetTitle>
            <SheetDescription>Chuyển nhanh giữa các chức năng hệ thống</SheetDescription>
          </SheetHeader>

          <div className="flex items-center h-16 px-5 border-b border-white/10 gap-3 shrink-0">
            <div className="flex items-center justify-center w-9 h-9 rounded-lg bg-primary text-primary-foreground font-bold text-sm shadow-sm">
              MB
            </div>
            <div className="flex flex-col min-w-0">
              <span className="font-bold text-sm tracking-tight text-white truncate">
                Nhà Trọ Chị Lan
              </span>
              <span className="text-[11px] text-teal-200/75 leading-none">
                Quản lý nhà trọ mini
              </span>
            </div>
          </div>

          <div className="flex-1 flex flex-col justify-between overflow-y-auto px-3 py-4">
            <nav className="space-y-1">
              <div className="px-3 pb-2 text-[10px] font-semibold uppercase tracking-wider text-teal-200/60">
                {user?.role === "TENANT" ? "Cổng Cư Dân" : "Menu Vận Hành"}
              </div>
              {navItems.map((item) => {
                const Icon = item.icon;
                const isActive = pathname === item.href;

                return (
                  <Link
                    key={item.href}
                    href={item.href}
                    onClick={() => setMobileMenuOpen(false)}
                    className={cn(
                      "flex items-center gap-3 px-3 py-2.5 min-h-[44px] rounded-lg text-sm font-medium transition-all",
                      isActive
                        ? "bg-primary text-primary-foreground shadow-sm"
                        : "text-teal-100/85 hover:bg-white/10 hover:text-white"
                    )}
                  >
                    <Icon
                      className={cn(
                        "w-4 h-4 shrink-0",
                        isActive ? "text-primary-foreground" : "text-teal-300/80"
                      )}
                    />
                    <span className="truncate">{item.label}</span>
                  </Link>
                );
              })}
            </nav>

            <div className="pt-4 border-t border-white/10 mt-4">
              <Link
                href={isAuthenticated ? "/profile" : "/login"}
                onClick={() => setMobileMenuOpen(false)}
                className="flex items-center gap-3 px-3 py-2.5 rounded-lg bg-white/[0.06] hover:bg-white/[0.12] transition-colors mb-2"
              >
                <div className="w-8 h-8 shrink-0 rounded-full bg-primary/30 text-teal-100 flex items-center justify-center font-semibold text-xs">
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

              {isAuthenticated && (
                <button
                  type="button"
                  onClick={() => {
                    setMobileMenuOpen(false);
                    void logout("manual");
                  }}
                  className="w-full flex items-center gap-3 px-3 py-2.5 rounded-lg text-xs font-medium text-teal-100/85 hover:text-rose-200 hover:bg-rose-500/20 transition-colors min-h-[44px]"
                >
                  <LogOut className="w-4 h-4" />
                  <span>Đăng xuất</span>
                </button>
              )}
            </div>
          </div>
        </SheetContent>
      </Sheet>
    </>
  );
}
