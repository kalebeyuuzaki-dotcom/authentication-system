using Microsoft.EntityFrameworkCore;
using Portifolio.Models.Data;
using Portifolio.Models.Domain;
using Portifolio.Models.Result;

namespace Portifolio.Services.PasswordRecovery
{
    public class ConfirmCodePasswordRecoverService : IConfirmCodePasswordRecoverService
    {
        private const int MaxFailedAttempts = 3;
        private const string MaxAttemptsMessage = "Número máximo de tentativas excedido. Solicite um novo código.";
        private const string InvalidCodeMessage = "Código inválido. Tente novamente.";
        private const string ExpiredCodeMessage = "Este código de verificação expirou. Solicite um novo envio.";

        private readonly AppDbContext _context;

        public ConfirmCodePasswordRecoverService(AppDbContext appDbContext)
        {
            _context = appDbContext;
        }

        public async Task<ResultPattern> ValidateCodePasswordRecoverAsync(string email, string code)
        {
            var normalizedEmail = email.Trim().ToLower();

            var request = await _context.RecoverPasswordRequests
                .Where(p => p.Email == normalizedEmail)
                .OrderByDescending(p => p.ExpiresAt)
                .FirstOrDefaultAsync();

            if (request == null)
            {
                return ResultPattern.Failure(InvalidCodeMessage);
            }

            if (request.AccessFailedCount >= MaxFailedAttempts)
            {
                return ResultPattern.Failure(MaxAttemptsMessage);
            }

            if (request.ExpiresAt < DateTime.UtcNow)
            {
                return ResultPattern.Failure(ExpiredCodeMessage);
            }

            if (request.VerificationCode != code)
            {
                return await RegisterFailedAttemptAsync(request);
            }

            return ResultPattern.Success();
        }

        private async Task<ResultPattern> RegisterFailedAttemptAsync(RecoverPasswordRequest request)
        {
            request.AccessFailedCount += 1;
            await _context.SaveChangesAsync();

            var remainingAttempts = MaxFailedAttempts - request.AccessFailedCount;

            return remainingAttempts <= 0
                ? ResultPattern.Failure(MaxAttemptsMessage)
                : ResultPattern.Failure(InvalidCodeMessage);
        }
    }
}