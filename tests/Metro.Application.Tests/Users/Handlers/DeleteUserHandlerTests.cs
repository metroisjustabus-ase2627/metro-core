using Metro.Application.Results;
using Metro.Application.Users.Commands;
using Metro.Application.Users.Handlers;
using Metro.Domain.Users;
using Metro.Domain.Users.Entities;
using Metro.Domain.Users.Repositories;
using Metro.Shared.Data;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Metro.Application.Tests.Users.Handlers;

public class DeleteUserHandlerTests
{
    private readonly IUnityOfWork _unityOfWork = Substitute.For<IUnityOfWork>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly DeleteUserHandler _sut;

    public DeleteUserHandlerTests()
    {
        _sut = new DeleteUserHandler(_unityOfWork, _userRepository);
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    public async Task Handle_WhenUserNotFound_ReturnsNotFound()
    {
        var id = Guid.NewGuid();
        _userRepository.GetById(id).Returns((User?)null);

        var result = await _sut.Handle(new DeleteUserCommand { Id = id }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.NotFound);
        await _userRepository.DidNotReceive().Update(Arg.Any<User>());
        await _unityOfWork.DidNotReceive().BeginAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    [Trait("Requirement", "FR-HIS-02")]
    public async Task Handle_WhenValid_SoftDeactivatesUser_AndReturnsOk()
    {
        var user = new User("Ana", "ana@example.com", "1", "1", "pwd", UserRoles.Passenger, isActive: true);
        _userRepository.GetById(user.Id).Returns(user);

        var result = await _sut.Handle(new DeleteUserCommand { Id = user.Id }, CancellationToken.None);

        result.Status.ShouldBe(ResultStatus.Ok);
        user.IsActive.ShouldBeFalse();
        await _unityOfWork.Received(1).BeginAsync(Arg.Any<CancellationToken>());
        await _userRepository.Received(1).Update(user);
        await _userRepository.DidNotReceive().Delete(Arg.Any<User>());
        await _unityOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenPersistFails_RollsBack_AndRethrows()
    {
        var user = new User("Ana", "ana@example.com", "1", "1", "pwd", UserRoles.Passenger, isActive: true);
        _userRepository.GetById(user.Id).Returns(user);
        _userRepository.Update(user).ThrowsAsync(new InvalidOperationException("db error"));

        await Should.ThrowAsync<InvalidOperationException>(() =>
            _sut.Handle(new DeleteUserCommand { Id = user.Id }, CancellationToken.None));
        await _unityOfWork.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await _unityOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }
}
