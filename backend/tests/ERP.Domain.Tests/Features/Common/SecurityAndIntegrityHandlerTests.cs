namespace ERP.Domain.Tests.Features.Common;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using ERP.Application.Abstractions.Repositories;
using ERP.Application.Behaviors;
using ERP.Application.Common.Exceptions;
using ERP.Application.Common.Models;
using ERP.Application.Features.Authentication.Commands;
using ERP.Application.Features.Authentication.Validators;
using ERP.Application.Features.Catalog.Commands;
using ERP.Application.Features.Catalog.Handlers;
using ERP.Application.Features.Finance.Commands;
using ERP.Application.Features.Finance.Handlers;
using ERP.Application.Features.HR.Commands;
using ERP.Application.Features.HR.Handlers;
using ERP.Application.Features.HR.Validators;
using ERP.Application.Features.Identity.Commands;
using ERP.Application.Features.Identity.DTOs;
using ERP.Application.Features.Identity.Handlers;
using ERP.Application.Features.Sales.Commands;
using ERP.Application.Features.Sales.Handlers;
using ERP.Domain.Catalog.Categories;
using ERP.Domain.HR.Departments;
using ERP.Domain.Identity.Permissions;
using ERP.Domain.Identity.Roles;
using ERP.Domain.Sales.Customers;
using ERP.Domain.Sales.Invoices;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Tests.TestDoubles;

using FluentAssertions;

using FluentValidation;

using MediatR;

using Microsoft.Extensions.Logging.Abstractions;

using Xunit;

public class SecurityAndIntegrityHandlerTests
{
    // =======================================================================
    // Gap 1: Role & Last-Administrator Guards (including DeleteRoleCommandHandler)
    // =======================================================================

    [Fact]
    public async Task LastAdministratorGuards_BlockDemoting_Deleting_OrRenamingLastAdmin()
    {
        var userRepo = new StubUserRepository(activeAdminCount: 1, targetRoles: [RoleConstants.Administrator]);
        var roleRepo = new StubRoleRepository(
            new RoleDto { Id = 1, Name = RoleConstants.Administrator, Permissions = "[]" },
            new RoleDto { Id = 2, Name = RoleConstants.Sales, Permissions = "[]" });
        var refreshRepo = new InMemoryRefreshTokenRepository();
        var unitOfWork = new FakeUnitOfWork();
        var adminUser = new FakeCurrentUserService("99", "admin@erpco.com", [RoleConstants.Administrator]);

        var changeRoleHandler = new ChangeUserRoleCommandHandler(userRepo, roleRepo, refreshRepo, adminUser, unitOfWork);
        await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            changeRoleHandler.Handle(new ChangeUserRoleCommand(10, 2), CancellationToken.None));

        var deleteUserHandler = new DeleteUserCommandHandler(userRepo, refreshRepo, adminUser, unitOfWork);
        await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            deleteUserHandler.Handle(new DeleteUserCommand(10), CancellationToken.None));

        var updateRoleHandler = new UpdateRoleCommandHandler(roleRepo, userRepo, refreshRepo, adminUser, unitOfWork);
        await Assert.ThrowsAsync<BusinessRuleValidationException>(() =>
            updateRoleHandler.Handle(new UpdateRoleCommand(1, "RenamedAdmin", "[]"), CancellationToken.None));
    }

    [Fact]
    public async Task UpdateUserCommandHandler_BlocksNonAdminFromModifyingAdministratorAccount()
    {
        var userRepo = new StubUserRepository(activeAdminCount: 1, targetRoles: [RoleConstants.Administrator]);
        var delegatedCaller = new FakeCurrentUserService("2", "subadmin@erpco.com", ["DelegatedIam"], Permissions.Users.Write);
        var adminCaller = new FakeCurrentUserService("1", "admin@erpco.com", [RoleConstants.Administrator]);

        var nonAdminHandler = new UpdateUserCommandHandler(userRepo, delegatedCaller);
        await FluentActions.Invoking(() => nonAdminHandler.Handle(
                new UpdateUserCommand(10, "Hijacked", "Admin", "attacker@evil.com"),
                CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>()
            .WithMessage("*Only an Administrator can modify an Administrator account*");

        var adminHandler = new UpdateUserCommandHandler(userRepo, adminCaller);
        var updated = await adminHandler.Handle(
            new UpdateUserCommand(10, "Legit", "Admin", "newadmin@erpco.com"),
            CancellationToken.None);
        updated.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteRoleCommandHandler_BlocksDeletingAdministrator_OwnRole_EscalatedRole_AndAssignedRole()
    {
        var roleRepo = new StubRoleRepository(
            new RoleDto { Id = 1, Name = RoleConstants.Administrator, Permissions = "[]" },
            new RoleDto { Id = 2, Name = "DelegatedIam", Permissions = "[\"Roles.Write\",\"Roles.Read\"]" },
            new RoleDto { Id = 3, Name = "FinanceCustom", Permissions = $"[\"{Permissions.Invoices.Pay}\"]" },
            new RoleDto { Id = 4, Name = "HelperRole", Permissions = "[\"Roles.Read\"]" });

        var userRepoWithNoAssignedUsers = new StubUserRepository(activeAdminCount: 1, targetRoles: [], activeUserIdsInRole: []);
        var adminCaller = new FakeCurrentUserService("1", "admin@erpco.com", [RoleConstants.Administrator]);
        var delegatedCaller = new FakeCurrentUserService(
            "2",
            "delegated@erpco.com",
            ["DelegatedIam"],
            Permissions.Roles.Read,
            Permissions.Roles.Write);

        // 1. Even Administrator cannot delete the Administrator role
        var adminHandler = new DeleteRoleCommandHandler(roleRepo, userRepoWithNoAssignedUsers, adminCaller);
        await FluentActions.Invoking(() => adminHandler.Handle(new DeleteRoleCommand(1), CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*Administrator role cannot be deleted*");

        // 2. Non-admin cannot delete their own assigned role
        var delegatedHandler = new DeleteRoleCommandHandler(roleRepo, userRepoWithNoAssignedUsers, delegatedCaller);
        await FluentActions.Invoking(() => delegatedHandler.Handle(new DeleteRoleCommand(2), CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>()
            .WithMessage("*cannot delete your own role*");

        // 3. Non-admin cannot delete a role holding permissions they do not possess
        await FluentActions.Invoking(() => delegatedHandler.Handle(new DeleteRoleCommand(3), CancellationToken.None))
            .Should().ThrowAsync<ForbiddenException>()
            .WithMessage("*permissions you do not possess*");

        // 4. Cannot delete a role that still has active users assigned
        var userRepoWithAssignedUsers = new StubUserRepository(activeAdminCount: 1, targetRoles: [], activeUserIdsInRole: [42]);
        var assignedRoleHandler = new DeleteRoleCommandHandler(roleRepo, userRepoWithAssignedUsers, delegatedCaller);
        await FluentActions.Invoking(() => assignedRoleHandler.Handle(new DeleteRoleCommand(4), CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*assigned to users cannot be deleted*");

        // 5. Valid deletion of an unassigned role whose permissions are a subset of caller's permissions succeeds
        var deleted = await delegatedHandler.Handle(new DeleteRoleCommand(4), CancellationToken.None);
        deleted.Should().BeTrue();
    }

    // =======================================================================
    // Gap 4: Referential-Integrity Delete Guards
    // =======================================================================

    [Fact]
    public async Task DeleteCustomerCommandHandler_WhenCustomerHasOrdersOrInvoices_ThrowsBusinessRuleValidationException()
    {
        var customer = new Customer("Acme Corp", "acme@example.com").WithId(5);
        var repo = new FakeCustomerRepository(customer) { HasOrdersOrInvoices = true };
        var uow = new FakeUnitOfWork();
        var cache = new FakeCacheService();

        var handler = new DeleteCustomerCommandHandler(repo, uow, cache);

        await FluentActions.Invoking(() => handler.Handle(new DeleteCustomerCommand(5), CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*associated orders or invoices*");
        uow.SaveCount.Should().Be(0);

        repo.HasOrdersOrInvoices = false;
        var deleted = await handler.Handle(new DeleteCustomerCommand(5), CancellationToken.None);
        deleted.Should().BeTrue();
        uow.SaveCount.Should().Be(1);
        cache.RemovedKeys.Should().Contain("Sales:Customer:5");
        cache.RemovedPrefixes.Should().Contain("Sales:Customers");
    }

    [Fact]
    public async Task DeleteDepartmentCommandHandler_WhenDepartmentHasEmployees_ThrowsBusinessRuleValidationException()
    {
        var department = new Department("Engineering").WithId(3);
        var repo = new FakeDepartmentRepository(department) { HasEmployees = true };
        var uow = new FakeUnitOfWork();
        var cache = new FakeCacheService();

        var handler = new DeleteDepartmentCommandHandler(repo, uow, cache);

        await FluentActions.Invoking(() => handler.Handle(new DeleteDepartmentCommand(3), CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*active employees*");
        uow.SaveCount.Should().Be(0);

        repo.HasEmployees = false;
        var deleted = await handler.Handle(new DeleteDepartmentCommand(3), CancellationToken.None);
        deleted.Should().BeTrue();
        uow.SaveCount.Should().Be(1);
        cache.RemovedPrefixes.Should().Contain("HR:Departments");
    }

    [Fact]
    public async Task DeleteCategoryCommandHandler_WhenCategoryHasProducts_ThrowsBusinessRuleValidationException()
    {
        var category = new Category("Electronics").WithId(4);
        var repo = new FakeCategoryRepository(category) { HasProducts = true };
        var uow = new FakeUnitOfWork();
        var cache = new FakeCacheService();

        var handler = new DeleteCategoryCommandHandler(repo, uow, cache);

        await FluentActions.Invoking(() => handler.Handle(new DeleteCategoryCommand(4), CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*category with products cannot be deleted*");
        uow.SaveCount.Should().Be(0);

        repo.HasProducts = false;
        var deleted = await handler.Handle(new DeleteCategoryCommand(4), CancellationToken.None);
        deleted.Should().BeTrue();
        uow.SaveCount.Should().Be(1);
        cache.RemovedKeys.Should().Contain("Catalog:Category:4");
        cache.RemovedPrefixes.Should().Contain("Catalog:Categories");
    }

    [Fact]
    public async Task DeleteInvoiceCommandHandler_WhenInvoiceIsPaid_ThrowsBusinessRuleValidationException()
    {
        var invoice = new Invoice(1, 1, System.DateTime.UtcNow.Date.AddDays(10)).WithId(8);
        invoice.AddLine("Consulting", 1, 200m);
        invoice.Send();
        invoice.Pay();

        var repo = new FakeInvoiceRepository(invoice);
        var uow = new FakeUnitOfWork();
        var cache = new FakeCacheService();
        var handler = new DeleteInvoiceCommandHandler(repo, uow, cache);

        await FluentActions.Invoking(() => handler.Handle(new DeleteInvoiceCommand(8), CancellationToken.None))
            .Should().ThrowAsync<BusinessRuleValidationException>()
            .WithMessage("*Paid invoices cannot be deleted*");
        uow.SaveCount.Should().Be(0);
    }

    // =======================================================================
    // Gap 5: MediatR ValidationBehavior Pipeline Tests (Void IRequest & Typed IRequest<TResponse>)
    // =======================================================================

    [Fact]
    public async Task ValidationBehavior_ValidatesVoidIRequestCommand_AndThrowsValidationExceptionOnFailure()
    {
        var validators = new IValidator<ChangePasswordCommand>[] { new ChangePasswordCommandValidator() };
        var behavior = new ValidationBehavior<ChangePasswordCommand, Unit>(
            validators,
            NullLogger<ValidationBehavior<ChangePasswordCommand, Unit>>.Instance);

        var nextCalled = false;
        RequestHandlerDelegate<Unit> next = _ =>
        {
            nextCalled = true;
            return Task.FromResult(Unit.Value);
        };

        var invalidCmd = new ChangePasswordCommand("OldPass123", "weak");
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            behavior.Handle(invalidCmd, next, CancellationToken.None));

        ex.Errors.Should().Contain(e => e.PropertyName == "NewPassword");
        nextCalled.Should().BeFalse();

        var validCmd = new ChangePasswordCommand("OldPass123", "StrongNew123");
        await behavior.Handle(validCmd, next, CancellationToken.None);
        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task ValidationBehavior_ValidatesTypedIRequestCommand_AndThrowsValidationExceptionOnFailure()
    {
        var validators = new IValidator<CreateDepartmentCommand>[] { new CreateDepartmentCommandValidator() };
        var behavior = new ValidationBehavior<CreateDepartmentCommand, int>(
            validators,
            NullLogger<ValidationBehavior<CreateDepartmentCommand, int>>.Instance);

        var nextCalled = false;
        RequestHandlerDelegate<int> next = _ =>
        {
            nextCalled = true;
            return Task.FromResult(42);
        };

        await Assert.ThrowsAsync<ValidationException>(() =>
            behavior.Handle(new CreateDepartmentCommand(""), next, CancellationToken.None));
        nextCalled.Should().BeFalse();

        var result = await behavior.Handle(new CreateDepartmentCommand("Operations"), next, CancellationToken.None);
        result.Should().Be(42);
        nextCalled.Should().BeTrue();
    }

    [Theory]
    [InlineData("=SUM(1,2)", "\"'=SUM(1,2)\"")]
    [InlineData("+cmd", "'+cmd")]
    [InlineData("-1+1", "'-1+1")]
    [InlineData("@SUM", "'@SUM")]
    [InlineData("\t=1", "'\t=1")]
    [InlineData("Normal Product", "Normal Product")]
    public void ExportReportCsv_EscapeCsv_NeutralizesFormulaInjection(string input, string expected)
    {
        var escaped = ERP.Application.Features.Reports.Queries.ExportReportCsvQueryHandler.EscapeCsv(input);
        escaped.Should().Be(expected);
    }

    private sealed class StubUserRepository(
        int activeAdminCount,
        IReadOnlyList<string> targetRoles,
        IReadOnlyList<int>? activeUserIdsInRole = null) : IUserRepository
    {
        public Task<PagedResult<UserDto>> GetPagedAsync(QueryOptions<UserDto>? options = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<UserDto>([], 0, page, pageSize));
        public Task<UserDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<UserDto?>(new UserDto { Id = id, Email = "admin@erpco.com" });
        public Task<int> CreateAsync(string firstName, string lastName, string email, string password, int roleId, CancellationToken cancellationToken = default)
            => Task.FromResult(1);
        public Task<bool> UpdateProfileAsync(int id, string firstName, string lastName, string email, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> ChangeRoleAsync(int id, int roleId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> SoftDeleteAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<IReadOnlyList<string>> GetRoleNamesAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult(targetRoles);
        public Task<int> CountActiveUsersInRoleAsync(string roleName, CancellationToken cancellationToken = default)
            => Task.FromResult(activeAdminCount);
        public Task<IReadOnlyList<int>> GetActiveUserIdsInRoleAsync(int roleId, CancellationToken cancellationToken = default)
            => Task.FromResult(activeUserIdsInRole ?? []);
    }

    private sealed class StubRoleRepository(params RoleDto[] roles) : IRoleRepository
    {
        public Task<PagedResult<RoleDto>> GetPagedAsync(QueryOptions<RoleDto>? options = null, int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<RoleDto>(roles, roles.Length, page, pageSize));
        public Task<RoleDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(roles.FirstOrDefault(r => r.Id == id));
        public Task<int> CreateAsync(string name, string permissions, CancellationToken cancellationToken = default)
            => Task.FromResult(1);
        public Task<bool> UpdateAsync(int id, string name, string permissions, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
    }
}
