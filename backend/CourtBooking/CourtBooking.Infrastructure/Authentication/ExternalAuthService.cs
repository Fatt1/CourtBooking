using CourtBooking.Application.Abstractions.Authentication;
using CourtBooking.SharedKernel;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourtBooking.Infrastructure.Authentication;

internal sealed class ExternalAuthService(
    IOptions<ExternalAuthOptions> options,
    ILogger<ExternalAuthService> logger) : IExternalAuthService
{
    private readonly ExternalAuthOptions _options = options.Value;

    public async Task<Result<ExternalAuthUserInfo>> VerifyGoogleTokenAsync(string idToken, CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings();

            if (!string.IsNullOrWhiteSpace(_options.Google.ClientId))
            {
                settings.Audience = [_options.Google.ClientId];
            }

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);

            if (string.IsNullOrWhiteSpace(payload.Email))
            {
                return Result.Failure<ExternalAuthUserInfo>(new BadError("Tài khoản Google không cung cấp địa chỉ email."));
            }

            var userInfo = new ExternalAuthUserInfo(
                Provider: "Google",
                ProviderKey: payload.Subject,
                Email: payload.Email,
                FullName: payload.Name ?? payload.Email,
                PictureUrl: payload.Picture);

            return Result.Success(userInfo);
        }
        catch (InvalidJwtException ex)
        {
            logger.LogWarning(ex, "Xác thực Google ID Token thất bại.");
            return Result.Failure<ExternalAuthUserInfo>(new BadError("Mã xác thực Google không hợp lệ hoặc đã hết hạn."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Lỗi xảy ra trong quá trình xác thực Google Token.");
            return Result.Failure<ExternalAuthUserInfo>(new BadError("Không thể xác thực với Google lúc này."));
        }
    }
}
