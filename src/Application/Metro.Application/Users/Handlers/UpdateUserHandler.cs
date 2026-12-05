using Metro.Domain.Auth.Services;
using Metro.Application.Users.Commands;
using Metro.Domain.Users.Repositories;
using Metro.Shared.Data;
using Metro.Application.Messaging;
using Metro.Application.Results;

namespace Metro.Application.Users.Handlers
{
    public class UpdateUserHandler : IHandler<UpdateUserCommand, object?>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IUserRepository _userRepository;
        private readonly IPasswordService _passwordService;

        public UpdateUserHandler(
            IUnityOfWork unityOfWork,
            IUserRepository userRepository,
            IPasswordService passwordService)
        {
            _unityOfWork = unityOfWork;
            _userRepository = userRepository;
            _passwordService = passwordService;
        }

        public async Task<ApiResult<object?>> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
        {
            var entity = await _userRepository.GetById(request.Id);
            if (entity == null)
            {
                return ApiResult<object?>.NotFound();
            }

            entity.Update(
                name: request.Name,
                email: request.Email.Trim().ToLowerInvariant(),
                document: request.Document,
                phone: request.Phone,
                role: request.Role,
                isActive: request.IsActive
            );

            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                var hashedPassword = _passwordService.HashPassword(request.Password);
                entity.UpdatePassword(hashedPassword);
            }

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _userRepository.Update(entity);
                await _unityOfWork.CommitAsync(cancellationToken);
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }

            return ApiResult<object?>.Ok(message: "Request processed successfully.");
        }
    }
}
