namespace ERP.Application.Common.Exceptions;

using System;

public sealed class ForbiddenException(string message) : Exception(message);
