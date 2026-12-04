import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { toast } from 'sonner';
import { Loader2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useExternalLoginMutation } from '@/api/auth';
import { getApiErrorMessage } from '@/types/api';
import { renderGoogleButton } from '@/lib/socialAuth';

interface SocialAuthSectionProps {
  mode?: 'login' | 'register';
  redirectUrl?: string;
}

export function SocialAuthSection({ mode = 'login', redirectUrl }: SocialAuthSectionProps) {
  const navigate = useNavigate();
  const googleBtnRef = useRef<HTMLDivElement>(null);
  const [isGoogleLoading, setIsGoogleLoading] = useState(false);

  const { mutateAsync: externalLogin } = useExternalLoginMutation();

  const handleGoogleSuccess = async (token: string) => {
    try {
      setIsGoogleLoading(true);

      await externalLogin({ provider: 'Google', token });
      toast.success(
        mode === 'register'
          ? `Đăng ký và liên kết Google thành công!`
          : `Đăng nhập bằng Google thành công!`
      );

      const searchParams = new URLSearchParams(window.location.search);
      const target = redirectUrl || searchParams.get('redirect') || '/';
      navigate(target);
    } catch (err: unknown) {
      toast.error(
        getApiErrorMessage(
          err,
          `Đăng nhập bằng Google thất bại. Vui lòng thử lại sau!`
        )
      );
    } finally {
      setIsGoogleLoading(false);
    }
  };

  // Khởi tạo Google One-Tap / Button render
  useEffect(() => {
    if (!googleBtnRef.current) return;

    let isMounted = true;
    const computedWidth = googleBtnRef.current.clientWidth
      ? Math.min(Math.max(googleBtnRef.current.clientWidth, 280), 400)
      : 384;

    renderGoogleButton(
      googleBtnRef.current,
      (idToken) => {
        if (isMounted) {
          handleGoogleSuccess(idToken);
        }
      },
      {
        text: mode === 'register' ? 'signup_with' : 'continue_with',
        theme: 'outline',
        size: 'large',
        width: computedWidth,
      }
    ).catch(() => {
      // Fallback nếu không tải được GSI
    });

    return () => {
      isMounted = false;
    };
  }, [mode]);

  return (
    <div className="space-y-4 pt-1">
      <div className="relative">
        <div className="absolute inset-0 flex items-center">
          <span className="w-full border-t border-border/80" />
        </div>
        <div className="relative flex justify-center text-xs uppercase">
          <span className="bg-card px-2.5 text-muted-foreground font-semibold text-[11px] tracking-wider">
            {mode === 'register' ? 'Hoặc đăng ký bằng' : 'Hoặc tiếp tục với'}
          </span>
        </div>
      </div>

      <div className="min-w-0">
        {/* Nút Google chuẩn từ Google Identity Services - căn giữa tuyệt đối */}
        <div className="w-full flex justify-center items-center min-h-[44px]">
          {isGoogleLoading ? (
            <Button
              type="button"
              variant="outline"
              disabled
              className="w-full h-11 rounded-xl border-border/80 font-medium text-xs cursor-wait"
            >
              <Loader2 className="mr-2 size-4 animate-spin text-muted-foreground" />
              Đang xác thực Google...
            </Button>
          ) : (
            <div
              ref={googleBtnRef}
              className="w-full flex justify-center items-center text-center [&>div]:!mx-auto [&>div]:!flex [&>div]:!justify-center [&>iframe]:!mx-auto"
            />
          )}
        </div>

      </div>
    </div>
  );
}
