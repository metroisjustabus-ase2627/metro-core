using Metro.Domain.Auth.Services;
using Metro.Application.Users.Commands;
using Metro.Domain.Users;
using Metro.Domain.Users.Entities;
using Metro.Application.Users.Handlers;
using Metro.Domain.Users.Repositories;
using Metro.Application.Users.Repositories;
using Metro.Application.Users.ViewModels;
using Metro.Shared.Data;
using Metro.Application.Results;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Metro.Application.Tests.Users.Handlers;

public class CreateUserHandlerTests
{
    private readonly IUnityOfWork _unityOfWork = Substitute.For<IUnityOfWork>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IUserQueryRepository _userQueryRepository = Substitute.For<IUserQueryRepository>();
    private readonly IPasswordService _passwordService = Substitute.For<IPasswordService>();
    private readonly CreateUserHandler _sut;

    public CreateUserHandlerTests()
    {
        _passwordService.HashPassword(Arg.Any<string>()).Returns("hashed-password");
        _sut = new CreateUserHandler(_unityOfWork, _userRepository, _userQueryRepository, _passwordService);
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    public async Task Handle_WhenEmailAlreadyExists_ReturnsConflict_AndDoesNotPersist()
    {
        var command = CreateCommand();
        _userQueryRepository.GetByEmail(command.Email).Returns(new GetUserViewModel
        {
            Id = Guid.NewGuid(),
            Name = "Existing",
            Email = command.Email,
            Document = "1",
            Phone = "1",
            Role = UserRoles.Passenger,
            IsActive = true
        });

        var result = await _sut.Handle(command, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Message.ShouldBe("Email is already registered.");
        result.Data.ShouldBeNull();
        await _userRepository.DidNotReceive().Create(Arg.Any<User>());
        await _unityOfWork.DidNotReceive().BeginAsync(Arg.Any<CancellationToken>());
        await _unityOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    [Trait("Requirement", "FR-ACC-02")]
    public async Task Handle_WhenValid_CreatesUser_AndReturnsCreatedWithId()
    {
        var command = CreateCommand(role: UserRoles.Staff);
        _userQueryRepository.GetByEmail(command.Email).Returns((GetUserViewModel?)null);

        User? created = null;
        _userRepository
            .When(x => x.Create(Arg.Any<User>()))
            .Do(ci => created = ci.Arg<User>());

        var result = await _sut.Handle(command, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Created);
        result.Data.ShouldNotBeNull();
        result.Data!.Id.ShouldBe(created!.Id);
        created.Name.ShouldBe(command.Name);
        created.Email.ShouldBe(command.Email);
        created.Role.ShouldBe(UserRoles.Staff);
        created.IsActive.ShouldBeTrue();

        await _unityOfWork.Received(1).BeginAsync(Arg.Any<CancellationToken>());
        await _userRepository.Received(1).Create(Arg.Any<User>());
        await _unityOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        await _unityOfWork.DidNotReceive().RollbackAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    public async Task Handle_WhenPersistFails_RollsBack_AndRethrows()
    {
        var command = CreateCommand();
        _userQueryRepository.GetByEmail(command.Email).Returns((GetUserViewModel?)null);
        _userRepository
            .Create(Arg.Any<User>())
            .ThrowsAsync(new InvalidOperationException("db error"));

        await Should.ThrowAsync<InvalidOperationException>(() => _sut.Handle(command, CancellationToken.None));
        await _unityOfWork.Received(1).BeginAsync(Arg.Any<CancellationToken>());
        await _unityOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _unityOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    public async Task Handle_WhenConcurrentUniqueViolationOccurs_RollsBack_AndReturnsConflict()
    {
        var command = CreateCommand();
        _userQueryRepository.GetByEmail(command.Email).Returns((GetUserViewModel?)null);
        _unityOfWork
            .CommitAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new Exception("db update failed", new FakeUniqueViolationException("23505", "IX_User_Email")));

        var result = await _sut.Handle(command, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Message.ShouldBe("Email is already registered.");
        await _unityOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }

    private sealed class FakeUniqueViolationException : Exception
    {
        public string SqlState { get; }
        public string ConstraintName { get; }

        public FakeUniqueViolationException(string sqlState, string constraintName)
            : base("duplicate key value violates unique constraint")
        {
            SqlState = sqlState;
            ConstraintName = constraintName;
        }
    }

    private static CreateUserCommand CreateCommand(string role = UserRoles.Passenger) => new()
    {
        Name = "Ana Silva",
        Email = "ana@example.com",
        Document = "12345678900",
        Phone = "11999999999",
        Password = "Secret123!",
        Role = role
    };
}
