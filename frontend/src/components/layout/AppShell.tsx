"use client";

import * as React from "react";
import { Sidebar } from "./Sidebar";
import { Header } from "./Header";
import { BottomNav } from "./BottomNav";

interface AppShellProps {
  children: React.ReactNode;
  title?: string;
}

interface FloatingTooltipState {
  text: string;
  x: number;
  y: number;
  placement: "top" | "bottom";
}

function IconHoverTooltipOverlay() {
  const [tooltip, setTooltip] = React.useState<FloatingTooltipState | null>(null);
  const activeElRef = React.useRef<HTMLElement | null>(null);

  React.useEffect(() => {
    const resolveTarget = (raw: EventTarget | null): { el: HTMLElement; text: string } | null => {
      if (!(raw instanceof Element)) return null;
      const el = raw.closest<HTMLElement>("button, a, [data-tooltip]");
      if (!el) return null;

      const explicit = el.getAttribute("data-tooltip")?.trim();
      if (explicit) {
        return { el, text: explicit };
      }

      const ariaLabel = el.getAttribute("aria-label")?.trim();
      if (!ariaLabel) return null;

      const hasIcon = el.querySelector("svg") !== null;
      const visibleText = (el.textContent ?? "").trim();
      // Chỉ hiển thị tooltip cho nút biểu tượng (không có chữ hoặc chỉ có số badge ngắn)
      if (hasIcon && visibleText.length <= 3) {
        return { el, text: ariaLabel };
      }

      return null;
    };

    const handleMouseOver = (event: MouseEvent) => {
      const found = resolveTarget(event.target);
      if (!found) {
        activeElRef.current = null;
        setTooltip(null);
        return;
      }

      if (activeElRef.current === found.el) return;
      activeElRef.current = found.el;

      const rect = found.el.getBoundingClientRect();
      const placeBottom = rect.top < 44;
      const centerX = Math.min(
        Math.max(rect.left + rect.width / 2, 56),
        window.innerWidth - 56
      );

      setTooltip({
        text: found.text,
        x: centerX,
        y: placeBottom ? rect.bottom + 8 : rect.top - 8,
        placement: placeBottom ? "bottom" : "top",
      });
    };

    const handleMouseOut = (event: MouseEvent) => {
      if (!activeElRef.current) return;
      const next = event.relatedTarget;
      if (next instanceof Node && activeElRef.current.contains(next)) {
        return;
      }
      activeElRef.current = null;
      setTooltip(null);
    };

    const clear = () => {
      activeElRef.current = null;
      setTooltip(null);
    };

    document.addEventListener("mouseover", handleMouseOver);
    document.addEventListener("mouseout", handleMouseOut);
    document.addEventListener("mousedown", clear);
    window.addEventListener("scroll", clear, true);
    window.addEventListener("blur", clear);

    return () => {
      document.removeEventListener("mouseover", handleMouseOver);
      document.removeEventListener("mouseout", handleMouseOut);
      document.removeEventListener("mousedown", clear);
      window.removeEventListener("scroll", clear, true);
      window.removeEventListener("blur", clear);
    };
  }, []);

  if (!tooltip) return null;

  return (
    <div
      role="tooltip"
      style={{
        left: `${tooltip.x}px`,
        top: `${tooltip.y}px`,
        transform:
          tooltip.placement === "top"
            ? "translate(-50%, -100%)"
            : "translate(-50%, 0)",
      }}
      className="fixed z-[100] pointer-events-none whitespace-nowrap rounded-md bg-[#0B2524] px-2.5 py-1 text-[11px] font-medium text-white shadow-md"
    >
      {tooltip.text}
    </div>
  );
}

export function AppShell({ children, title }: AppShellProps) {
  return (
    <div className="min-h-screen bg-background font-sans antialiased text-foreground flex flex-col md:flex-row overflow-x-hidden">
      {/* Desktop Sidebar (hidden on mobile) */}
      <Sidebar />

      {/* Main Content Area */}
      <div className="flex-1 flex flex-col md:pl-64 min-w-0">
        <Header title={title} />
        <main className="flex-1 p-4 pb-24 md:p-6 md:pb-8 max-w-7xl w-full mx-auto">
          {children}
        </main>
      </div>

      {/* Mobile Bottom Navigation (hidden on desktop) */}
      <BottomNav />

      {/* Instant Hover Tooltip cho toàn bộ nút biểu tượng */}
      <IconHoverTooltipOverlay />
    </div>
  );
}
