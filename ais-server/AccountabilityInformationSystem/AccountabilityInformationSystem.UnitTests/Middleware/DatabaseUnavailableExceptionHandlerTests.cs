using System.Reflection;
using AccountabilityInformationSystem.Api.Middleware;
using Microsoft.Data.SqlClient;

namespace AccountabilityInformationSystem.UnitTests.Middleware;

public sealed class DatabaseUnavailableExceptionHandlerTests
{
    [Theory]
    [InlineData(40613, 14)] // Azure SQL: paused or resuming
    [InlineData(53, 20)] // server not reached, Windows
    [InlineData(0, 20)] // server not reached, Linux
    public void ConnectionErrors_AreUnavailable_AlsoInsideARetryException(int number, byte errorClass)
    {
        SqlException sql = CreateSqlException(number, errorClass);

        Assert.True(DatabaseUnavailableExceptionHandler.IsDatabaseUnavailable(sql));
        Assert.True(DatabaseUnavailableExceptionHandler.IsDatabaseUnavailable(new InvalidOperationException("retries used up", sql)));
    }

    [Theory]
    [InlineData(-2, 11)] // a timeout: the command may have run
    [InlineData(2601, 14)]
    [InlineData(1205, 13)]
    public void OtherDatabaseErrors_AreNot(int number, byte errorClass)
        => Assert.False(DatabaseUnavailableExceptionHandler.IsDatabaseUnavailable(CreateSqlException(number, errorClass)));

    [Fact]
    public void OtherExceptions_AreNot()
    {
        Assert.False(DatabaseUnavailableExceptionHandler.IsDatabaseUnavailable(new InvalidOperationException()));
        Assert.False(DatabaseUnavailableExceptionHandler.IsDatabaseUnavailable(null));
    }

    // SqlException has no public constructor.
    private static SqlException CreateSqlException(int number, byte errorClass)
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        SqlErrorCollection errors = (SqlErrorCollection)typeof(SqlErrorCollection).GetConstructors(Hidden)[0].Invoke([]);
        ConstructorInfo errorConstructor = typeof(SqlError).GetConstructors(Hidden).OrderBy(c => c.GetParameters().Length).First();
        object?[] arguments = errorConstructor.GetParameters().Select(p => p.Name == "infoNumber" ? number
            : p.Name == "errorClass" ? errorClass
            : p.ParameterType == typeof(string) ? "test"
            : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
        typeof(SqlErrorCollection).GetMethod("Add", Hidden)!.Invoke(errors, [errorConstructor.Invoke(arguments)]);
        MethodInfo create = typeof(SqlException).GetMethods(Hidden)
            .First(m => m.Name == "CreateException" && m.GetParameters().Length == 2);
        return (SqlException)create.Invoke(null, [errors, "test"])!;
    }
}
