namespace ERP.Domain.HR.Employees;

using System;

using ERP.Domain.HR.Departments;
using ERP.Domain.Shared.Base;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Shared.ValueObjects;

public class Employee : SoftDeletableEntity
{
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public string Phone { get; private set; } = string.Empty;
    public int DepartmentId { get; private set; }
    public string Position { get; private set; } = string.Empty;
    public DateTime HireDate { get; private set; }
    public Money Salary { get; private set; } = null!;
    public int? UserId { get; private set; }


    public Department? Department { get; private set; }

    private Employee() { }

    public Employee(
        string firstName,
        string lastName,
        string email,
        string phone,
        int departmentId,
        string position,
        DateTime hireDate,
        decimal salary)
    {
        ValidateAndAssignDetails(firstName, lastName, email, phone, departmentId, position, hireDate, salary);
    }

    public void UpdateDetails(
        string firstName,
        string lastName,
        string email,
        string phone,
        int departmentId,
        string position,
        DateTime hireDate,
        decimal salary)
    {
        ValidateAndAssignDetails(firstName, lastName, email, phone, departmentId, position, hireDate, salary);
    }

    public void LinkUser(int? userId)
    {
        if (userId is <= 0)
            throw new BusinessRuleValidationException("User ID must be valid.");

        UserId = userId;
    }

    private void ValidateAndAssignDetails(
        string firstName,
        string lastName,
        string email,
        string phone,
        int departmentId,
        string position,
        DateTime hireDate,
        decimal salary)
    {
        if (string.IsNullOrWhiteSpace(firstName))
            throw new BusinessRuleValidationException("First name is required.");

        if (string.IsNullOrWhiteSpace(lastName))
            throw new BusinessRuleValidationException("Last name is required.");

        if (departmentId <= 0)
            throw new BusinessRuleValidationException("Department ID must be valid.");

        if (string.IsNullOrWhiteSpace(position))
            throw new BusinessRuleValidationException("Position is required.");

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Email = new Email(email);
        Phone = phone?.Trim() ?? string.Empty;
        DepartmentId = departmentId;
        Position = position.Trim();
        HireDate = hireDate;
        Salary = new Money(salary);
    }
}
