"use client";

import * as React from "react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { toast } from "sonner";
import {
  AlertCircle,
  ArrowLeft,
  CheckCircle2,
  Eye,
  EyeOff,
  Loader2,
  Lock,
  ShieldCheck,
} from "lucide-react";
import { Input } from "@/components/ui/input";
import { Button } from "@/components/ui/button";
import { authApi } from "@/lib/api-client";
import type { ApiResponse } from "@/types/api";

const resetSchema = z
  .object({
    newPassword: z
      .string()
      .min(8, "Mật khẩu mới phải có ít nhất 8 ký tự.")
      .max(128, "Mật khẩu không được vượt quá 128 ký tự."),
    confirmPassword: z.string().min(1, "Vui lòng xác nhận mật khẩu mới."),
  })
  .refine((data) => data.newPassword === data.confirmPassword, {
    message: "Mật khẩu xác nhận không khớp.",
    path: ["confirmPassword"],
  });

type ResetFormValues = z.infer<typeof resetSchema>;

function ResetPasswordContent() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const email = (searchParams.get("email") ?? "").trim();
  const token = (searchParams.get("token") ?? "").trim();

  const [showPassword, setShowPassword] = React.useState(false);
  const [serverError, setServerError] = React.useState<string | null>(null);
  const [isDone, setIsDone] = React.useState(false);

  const hasValidParams = Boolean(email && token);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<ResetFormValues>({
    resolver: zodResolver(resetSchema),
    defaultValues: {
      newPassword: "",
      confirmPassword: "",
    },
  });

  const onSubmit = async (values: ResetFormValues) => {
    if (!hasValidParams) {
      setServerError("Liên kết đặt lại mật khẩu không đầy đủ hoặc không hợp lệ.");
      return;
    }

    setServerError(null);
    try {
      const response = await authApi.resetPassword({
        email,
        resetToken: token,
        newPassword: values.newPassword,
        confirmPassword: values.confirmPassword,
      });

      if (!response.success) {
        setServerError(response.message || "Không thể đặt lại mật khẩu.");
        return;
      }

      setIsDone(true);
      toast.success("Đặt lại mật khẩu thành công! Vui lòng đăng nhập lại.");
      window.setTimeout(() => {
        router.replace("/login");
      }, 1400);
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        setServerError(
          error.response?.data?.message ||
            "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn."
        );
      } else {
        setServerError("Đã xảy ra lỗi khi đặt lại mật khẩu. Vui lòng thử lại.");
      }
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center bg-background px-4 py-10 overflow-x-hidden">
      <div className="w-full max-w-[440px] space-y-6">
        <div className="flex items-center gap-3">
          <div className="flex h-11 w-11 items-center justify-center rounded-xl bg-primary text-primary-foreground font-bold text-base shadow-sm">
            MB
          </div>
          <div>
            <div className="text-base font-bold tracking-tight text-foreground">
              Nhà Trọ Chị Lan
            </div>
            <div className="text-xs text-muted-foreground">
              Thiết lập mật khẩu mới
            </div>
          </div>
        </div>

        <div className="rounded-2xl border border-border bg-card p-6 sm:p-8 shadow-sm space-y-6">
          {isDone ? (
            <div className="space-y-4 text-center py-2">
              <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-emerald-50 text-emerald-700 border border-emerald-200">
                <CheckCircle2 className="h-6 w-6" />
              </div>
              <div className="space-y-1.5">
                <h1 className="text-xl font-bold text-foreground">
                  Đã cập nhật mật khẩu
                </h1>
                <p className="text-sm text-muted-foreground">
                  Mật khẩu mới đã có hiệu lực. Đang chuyển về trang đăng nhập...
                </p>
              </div>
              <Link href="/login" className="block pt-2">
                <Button className="w-full min-h-[44px]">Đăng nhập ngay</Button>
              </Link>
            </div>
          ) : (
            <>
              <div className="space-y-1.5">
                <div className="inline-flex h-10 w-10 items-center justify-center rounded-xl bg-accent text-primary border border-teal-200/80 mb-1">
                  <ShieldCheck className="h-5 w-5" />
                </div>
                <h1 className="text-2xl font-bold tracking-tight text-foreground">
                  Đặt lại mật khẩu
                </h1>
                <p className="text-sm text-muted-foreground">
                  {email
                    ? `Nhập mật khẩu mới cho tài khoản ${email}.`
                    : "Nhập mật khẩu mới để khôi phục quyền truy cập."}
                </p>
              </div>

              {!hasValidParams && (
                <div
                  role="alert"
                  className="flex items-start gap-2.5 rounded-xl border border-red-200 bg-red-50 px-3.5 py-3 text-xs font-medium text-red-700"
                >
                  <AlertCircle className="h-4 w-4 shrink-0 mt-0.5 text-red-600" />
                  <span>
                    Liên kết đặt lại mật khẩu không hợp lệ. Vui lòng yêu cầu gửi lại email khôi phục mới.
                  </span>
                </div>
              )}

              <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
                <div className="space-y-1.5">
                  <label
                    htmlFor="reset-password"
                    className="block text-sm font-medium text-foreground"
                  >
                    Mật khẩu mới
                  </label>
                  <div className="relative">
                    <Lock className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                    <Input
                      id="reset-password"
                      type={showPassword ? "text" : "password"}
                      autoComplete="new-password"
                      placeholder="Ít nhất 8 ký tự"
                      className="pl-10 pr-20 h-11 text-sm"
                      disabled={!hasValidParams || isSubmitting}
                      {...register("newPassword")}
                    />
                    <button
                      type="button"
                      onClick={() => setShowPassword((prev) => !prev)}
                      className="absolute right-2 top-1/2 -translate-y-1/2 inline-flex items-center gap-1 rounded-md px-2.5 py-1.5 text-xs font-medium text-muted-foreground hover:text-foreground hover:bg-muted/70"
                    >
                      {showPassword ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
                      <span>{showPassword ? "Ẩn" : "Hiện"}</span>
                    </button>
                  </div>
                  {errors.newPassword && (
                    <p className="text-xs font-medium text-destructive">
                      {errors.newPassword.message}
                    </p>
                  )}
                </div>

                <div className="space-y-1.5">
                  <label
                    htmlFor="reset-confirm"
                    className="block text-sm font-medium text-foreground"
                  >
                    Xác nhận mật khẩu mới
                  </label>
                  <div className="relative">
                    <Lock className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                    <Input
                      id="reset-confirm"
                      type={showPassword ? "text" : "password"}
                      autoComplete="new-password"
                      placeholder="Nhập lại mật khẩu mới"
                      className="pl-10 h-11 text-sm"
                      disabled={!hasValidParams || isSubmitting}
                      {...register("confirmPassword")}
                    />
                  </div>
                  {errors.confirmPassword && (
                    <p className="text-xs font-medium text-destructive">
                      {errors.confirmPassword.message}
                    </p>
                  )}
                </div>

                {serverError && (
                  <div
                    role="alert"
                    className="flex items-start gap-2 rounded-xl border border-red-200 bg-red-50 px-3.5 py-2.5 text-xs font-medium text-red-700"
                  >
                    <AlertCircle className="h-4 w-4 shrink-0 mt-0.5 text-red-600" />
                    <span>{serverError}</span>
                  </div>
                )}

                <Button
                  type="submit"
                  disabled={!hasValidParams || isSubmitting}
                  className="w-full min-h-[46px] text-sm font-semibold gap-2"
                >
                  {isSubmitting ? (
                    <>
                      <Loader2 className="h-4 w-4 animate-spin" />
                      Đang cập nhật...
                    </>
                  ) : (
                    "Lưu mật khẩu mới"
                  )}
                </Button>
              </form>

              <div className="flex items-center justify-between gap-2 text-xs">
                <Link
                  href="/login"
                  className="inline-flex items-center gap-1.5 font-medium text-primary hover:underline"
                >
                  <ArrowLeft className="h-3.5 w-3.5" />
                  Đăng nhập
                </Link>
                <Link
                  href="/forgot-password"
                  className="font-medium text-muted-foreground hover:text-foreground hover:underline"
                >
                  Gửi lại yêu cầu mới
                </Link>
              </div>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

export default function ResetPasswordPage() {
  return (
    <React.Suspense
      fallback={
        <div className="min-h-screen flex items-center justify-center bg-background">
          <Loader2 className="h-6 w-6 animate-spin text-primary" />
        </div>
      }
    >
      <ResetPasswordContent />
    </React.Suspense>
  );
}
