using Metro.Domain.Auth.Services;
using Metro.Application.Users.Commands;
using Metro.Domain.Users.Entities;
using Metro.Domain.Users.Repositories;
using Metro.Application.Users.Repositories;
using Metro.Application.Users.ViewModels;
using Metro.Shared.Data;
using Metro.Application.Messaging;
using Metro.Application.Results;

namespace Metro.Application.Users.Handlers
{
    public class CreateUserHandler : IHandler<CreateUserCommand, CreatedId>
    {
        private readonly IUnityOfWork _unityOfWork;
        private readonly IUserQueryRepository _userQueryRepository;
        private readonly IUserRepository _userRepository;
        private readonly IPasswordService _passwordService;

        public CreateUserHandler(
            IUnityOfWork unityOfWork,
            IUserRepository userRepository,
            IUserQueryRepository userQueryRepository,
            IPasswordService passwordService)
        {
            _unityOfWork = unityOfWork;
            _userRepository = userRepository;
            _userQueryRepository = userQueryRepository;
            _passwordService = passwordService;
        }

        public async Task<ApiResult<CreatedId>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            GetUserViewModel? userViewModel = await _userQueryRepository.GetByEmail(normalizedEmail);

            if (userViewModel is not null)
            {
                return ApiResult<CreatedId>.Conflict("Email is already registered.");
            }

            var hashedPassword = _passwordService.HashPassword(request.Password);

            var entity = new User(
                name: request.Name,
                email: normalizedEmail,
                document: request.Document,
                phone: request.Phone,
                password: hashedPassword,
                role: request.Role,
                isActive: true
            );

            await _unityOfWork.BeginAsync(cancellationToken);
            try
            {
                await _userRepository.Create(entity);
                await _unityOfWork.CommitAsync(cancellationToken);
                return ApiResult<CreatedId>.Created(new CreatedId(entity.Id));
            }
            catch (Exception ex) when (DatabaseExceptionInspector.IsUniqueViolation(ex))
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                return ApiResult<CreatedId>.Conflict("Email is already registered.");
            }
            catch
            {
                await _unityOfWork.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }
}
