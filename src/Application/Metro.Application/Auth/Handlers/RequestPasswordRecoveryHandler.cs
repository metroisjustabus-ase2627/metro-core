using Metro.Application.Auth.Commands;
using Metro.Domain.Auth.Services;
using Metro.Domain.Services;
using Metro.Shared.Data;
using Metro.Application.Messaging;
using Metro.Application.Results;
using Metro.Domain.Auth.Entities;
using Metro.Domain.Auth.Repositories;
using Metro.Domain.Users.Entities;
using Metro.Domain.Users.Repositories;

namespace Metro.Application.Auth.Handlers
{
    public class RequestPasswordRecoveryHandler : IHandler<RequestPasswordRecoveryCommand, object>
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordRecoveryCodeRepository _passwordRecoveryCodeRepository;
        private readonly IPasswordService _passwordService;
        private readonly IPasswordRecoverySettings _settings;
        private readonly IEmailService _emailService;
        private readonly IUnityOfWork _unityOfWork;

        public RequestPasswordRecoveryHandler(
            IUserRepository userRepository,
            IPasswordRecoveryCodeRepository passwordRecoveryCodeRepository,
            IPasswordService passwordService,
            IPasswordRecoverySettings settings,
            IEmailService emailService,
            IUnityOfWork unityOfWork)
        {
            _userRepository = userRepository;
            _passwordRecoveryCodeRepository = passwordRecoveryCodeRepository;
            _passwordService = passwordService;
            _settings = settings;
            _emailService = emailService;
            _unityOfWork = unityOfWork;
        }

        public async Task<ApiResult<object>> Handle(RequestPasswordRecoveryCommand request, CancellationToken cancellationToken)
        {
            var success = ApiResult<object>.Ok(message: "If the email is registered, you will receive a recovery code.");

            var user = await _userRepository.GetEmail(request.Email!.Trim().ToLowerInvariant());
            if (user is null || !user.IsActive)
            {
                return success;
            }

            var code = _passwordService.GenerateNumericCode(_settings.CodeLength);
            var entity = new PasswordRecoveryCode(
                user.Id,
                _passwordService.HashCode(code),
                DateTime.UtcNow.AddMinutes(_settings.CodeExpiresInMinutes),
                _settings.MaxAttempts);

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _passwordRecoveryCodeRepository.InvalidateAllActiveByUserId(user.Id);
                await _passwordRecoveryCodeRepository.Create(entity);
                await _unityOfWork.CommitAsync(cancellationToken);
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }

            await _emailService.Send(
                user.Email,
                "Password recovery",
                $"<p>Your recovery code is: <strong>{code}</strong></p><p>It is valid for {_settings.CodeExpiresInMinutes} minutes.</p>");

            return success;
        }
    }
}
