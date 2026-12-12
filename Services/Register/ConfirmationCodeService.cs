using Microsoft.EntityFrameworkCore;
using Portifolio.Models.Data;
using Portifolio.Models.Domain;
using Portifolio.Models.Result;

namespace Portifolio.Services.Register
{
    public class ConfirmationCodeService : IConfirmationCodeService
    {
        private const int MaxFailedAttempts = 3;
        private const string MaxAttemptsMessage = "Número máximo de tentativas excedido. Solicite um novo código.";
        private const string InvalidCodeMessage = "Código inválido. Tente novamente.";
        private const string ExpiredCodeMessage = "Este código de verificação expirou. Solicite um novo envio.";
        private const string FailOperationSQL = "Erro ao finalizar a criação da sua conta. Tente novamente.";

        private readonly AppDbContext _context;

        public ConfirmationCodeService(AppDbContext appDbContext)
        {
            _context = appDbContext;
        }

        public async Task<ResultPattern> VerifyCodeAndCreateUserAccountAsync(string email, string code)
        {
            var normalizedEmail = email.ToLower();

            // Se existir uma conta ativa no sistema, retorna mensagem de erro genérica ao usuário.
            var preRegister = await _context.PreRegisterRequests
                .Where(p => p.Email == normalizedEmail && !p.IsVerified)
                .OrderByDescending(p => p.ExpiresAt)
                .FirstOrDefaultAsync();

            if (preRegister == null)
            {
                return ResultPattern.Failure(InvalidCodeMessage);
            }

            if (preRegister.AccessFailedCount >= MaxFailedAttempts)
            {
                return ResultPattern.Failure(MaxAttemptsMessage);
            }

            if (preRegister.ExpiresAt < DateTime.UtcNow)
            {
                return ResultPattern.Failure(ExpiredCodeMessage);
            }

            if (preRegister.VerificationCode != code)
            {
                return await RegisterFailedAttemptAsync(preRegister);
            }

            return await CreateUserAsync(preRegister);
        }

        private async Task<ResultPattern> RegisterFailedAttemptAsync(PreRegisterRequest preRegister)
        {
            preRegister.AccessFailedCount += 1;
            await _context.SaveChangesAsync();

            var remainingAttempts = MaxFailedAttempts - preRegister.AccessFailedCount;

            return remainingAttempts <= 0
                ? ResultPattern.Failure(MaxAttemptsMessage)
                : ResultPattern.Failure($"Código inválido. Tente novamente.");
        }

        private async Task<ResultPattern> CreateUserAsync(PreRegisterRequest preRegister)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var user = new User
                {
                    Name = preRegister.Name,
                    Email = preRegister.Email,
                    Password = preRegister.PasswordHash
                };

                await _context.Users.AddAsync(user);
                preRegister.IsVerified = true;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                
                return ResultPattern.Success();
            }
            catch
            {
                await transaction.RollbackAsync();
                return ResultPattern.Failure(FailOperationSQL);
            }
        }
    }
}