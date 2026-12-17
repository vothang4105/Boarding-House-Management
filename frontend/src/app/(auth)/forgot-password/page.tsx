"use client";

import * as React from "react";
import Link from "next/link";
import axios from "axios";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import {
  AlertCircle,
  ArrowLeft,
  CheckCircle2,
  Loader2,
  Mail,
} from "lucide-react";
import { Input } from "@/components/ui/input";
import { Button } from "@/components/ui/button";
import { authApi } from "@/lib/api-client";
import type { ApiResponse } from "@/types/api";

const forgotSchema = z.object({
  email: z
    .string()
    .trim()
    .min(1, "Vui lòng nhập địa chỉ email.")
    .email("Địa chỉ email không đúng định dạng."),
});

type ForgotFormValues = z.infer<typeof forgotSchema>;

export default function ForgotPasswordPage() {
  const [submittedMessage, setSubmittedMessage] = React.useState<string | null>(null);
  const [serverError, setServerError] = React.useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<ForgotFormValues>({
    resolver: zodResolver(forgotSchema),
    defaultValues: { email: "" },
  });

  const onSubmit = async (values: ForgotFormValues) => {
    setServerError(null);
    try {
      const response = await authApi.forgotPassword({ email: values.email.trim() });
      setSubmittedMessage(
        response.message ||
          "Nếu email tồn tại trong hệ thống, liên kết đặt lại mật khẩu (hiệu lực 15 phút) đã được gửi."
      );
    } catch (error) {
      if (axios.isAxiosError<ApiResponse<null>>(error)) {
        setServerError(
          error.response?.data?.message ||
            "Không thể gửi yêu cầu lúc này. Vui lòng thử lại sau."
        );
      } else {
        setServerError("Không thể gửi yêu cầu lúc này. Vui lòng thử lại sau.");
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
              Khôi phục quyền truy cập tài khoản
            </div>
          </div>
        </div>

        <div className="rounded-2xl border border-border bg-card p-6 sm:p-8 shadow-sm space-y-6">
          {submittedMessage ? (
            <div className="space-y-4 text-center py-2">
              <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-emerald-50 text-emerald-700 border border-emerald-200">
                <CheckCircle2 className="h-6 w-6" />
              </div>
              <div className="space-y-1.5">
                <h1 className="text-xl font-bold text-foreground">
                  Kiểm tra hộp thư của bạn
                </h1>
                <p className="text-sm text-muted-foreground leading-relaxed">
                  {submittedMessage}
                </p>
              </div>
              <div className="pt-2 flex flex-col gap-2">
                <Link href="/login" className="block">
                  <Button className="w-full min-h-[44px]">
                    Quay lại trang đăng nhập
                  </Button>
                </Link>
                <Button
                  type="button"
                  variant="ghost"
                  className="w-full min-h-[40px] text-xs"
                  onClick={() => setSubmittedMessage(null)}
                >
                  Thử lại với địa chỉ email khác
                </Button>
              </div>
            </div>
          ) : (
            <>
              <div className="space-y-1.5">
                <h1 className="text-2xl font-bold tracking-tight text-foreground">
                  Quên mật khẩu
                </h1>
                <p className="text-sm text-muted-foreground leading-relaxed">
                  Nhập địa chỉ email đã đăng ký, hệ thống sẽ gửi liên kết đặt lại mật khẩu có hiệu lực trong 15 phút.
                </p>
              </div>

              <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
                <div className="space-y-1.5">
                  <label
                    htmlFor="forgot-email"
                    className="block text-sm font-medium text-foreground"
                  >
                    Địa chỉ Email
                  </label>
                  <div className="relative">
                    <Mail className="pointer-events-none absolute left-3.5 top-1/2 -translate-y-1/2 h-4 w-4 text-muted-foreground" />
                    <Input
                      id="forgot-email"
                      type="email"
                      autoComplete="email"
                      placeholder="ban@mbhms.vn"
                      className="pl-10 h-11 text-sm"
                      {...register("email")}
                    />
                  </div>
                  {errors.email && (
                    <p className="text-xs font-medium text-destructive">
                      {errors.email.message}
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
                  disabled={isSubmitting}
                  className="w-full min-h-[46px] text-sm font-semibold gap-2"
                >
                  {isSubmitting ? (
                    <>
                      <Loader2 className="h-4 w-4 animate-spin" />
                      Đang gửi liên kết...
                    </>
                  ) : (
                    "Gửi liên kết đặt lại mật khẩu"
                  )}
                </Button>
              </form>

              <Link
                href="/login"
                className="inline-flex items-center gap-1.5 text-xs font-medium text-primary hover:underline"
              >
                <ArrowLeft className="h-3.5 w-3.5" />
                Quay lại trang đăng nhập
              </Link>
            </>
          )}
        </div>
      </div>
    </div>
  );
}
