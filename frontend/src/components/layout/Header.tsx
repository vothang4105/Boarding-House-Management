"use client";

import * as React from "react";
import Link from "next/link";
import { Bell, LogOut, Wifi, WifiOff } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { useAuth } from "@/providers/AuthProvider";

interface HeaderProps {
  title?: string;
}

function getInitials(fullName?: string): string {
  if (!fullName) return "MB";
  const parts = fullName.trim().split(/\s+/);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

export function Header({ title = "Hệ thống Quản lý Nhà trọ" }: HeaderProps) {
  const { user, isAuthenticated, logout } = useAuth();
  const [isOnline, setIsOnline] = React.useState(true);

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

  return (
    <header className="sticky top-0 z-30 flex h-16 w-full items-center justify-between border-b border-border bg-card/95 px-4 backdrop-blur-md sm:px-6">
      {/* Left: Mobile Title or Desktop Breadcrumb */}
      <div className="flex items-center gap-3">
        <div className="flex items-center gap-2 md:hidden">
          <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-primary font-bold text-primary-foreground text-xs">
            MB
          </div>
          <span className="font-bold text-sm tracking-tight text-foreground truncate max-w-[140px] sm:max-w-none">
            MBHMS
          </span>
        </div>
        <div className="hidden md:flex md:items-center">
          <h1 className="text-base font-semibold text-foreground tracking-tight">
            {title}
          </h1>
        </div>
      </div>

      {/* Right: Network Status, Notifications & Quick Actions */}
      <div className="flex items-center gap-2">
        {/* Network Connectivity Badge */}
        <div className="flex items-center">
          {isOnline ? (
            <Badge
              variant="outline"
              className="gap-1 border-emerald-300 text-emerald-700 bg-emerald-50 text-[11px] py-0.5 px-2"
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
              <span>Ngoại tuyến</span>
            </Badge>
          )}
        </div>

        {/* Notifications Button */}
        <button
          type="button"
          aria-label="Thông báo hệ thống"
          className="relative flex h-11 w-11 items-center justify-center rounded-lg text-muted-foreground transition-colors hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
        >
          <Bell className="h-5 w-5" />
          <span className="absolute top-2.5 right-2.5 flex h-2 w-2">
            <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-primary opacity-75"></span>
            <span className="relative inline-flex rounded-full h-2 w-2 bg-primary"></span>
          </span>
        </button>

        {/* Mobile User Avatar & Logout */}
        {isAuthenticated ? (
          <div className="flex items-center gap-1 md:hidden">
            <Link
              href={user?.role === "TENANT" ? "/portal" : "/dashboard"}
              className="flex h-11 w-11 items-center justify-center rounded-lg"
              aria-label="Tài khoản cá nhân"
            >
              <div className="flex h-8 w-8 items-center justify-center rounded-full bg-primary/10 text-primary text-xs font-semibold">
                {getInitials(user?.fullName)}
              </div>
            </Link>
            <button
              type="button"
              onClick={() => void logout("manual")}
              aria-label="Đăng xuất"
              className="flex h-11 w-11 items-center justify-center rounded-lg text-muted-foreground hover:bg-destructive/10 hover:text-destructive transition-colors"
            >
              <LogOut className="h-4 w-4" />
            </button>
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
  );
}
