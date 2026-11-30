namespace Planner.Application.Common;

public sealed class NotFoundException(string message = "Data tidak ditemukan.") : Exception(message);
