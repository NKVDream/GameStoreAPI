using Npgsql;
using System.Data;

namespace GameStoreAPI.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection");
        }

        // === Общие методы для всех демонстраций ===

        public async Task InitializeTestDataAsync()
        {
            using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            // Создаем таблицы если их нет
            using var cmdCreate = new NpgsqlCommand(@"
                CREATE TABLE IF NOT EXISTS accounts (
                    accountid SERIAL PRIMARY KEY,
                    accountOwner VARCHAR(100) NOT NULL,
                    balance DECIMAL(10,2) NOT NULL
                );
                
                CREATE TABLE IF NOT EXISTS transactions (
                    transactionid SERIAL PRIMARY KEY,
                    accountid INTEGER REFERENCES accounts(accountid),
                    amount DECIMAL(10,2) NOT NULL,
                    transaction_date TIMESTAMP DEFAULT NOW()
                );", connection);
            await cmdCreate.ExecuteNonQueryAsync();

            // Очистка таблиц
            using var cmdClear = new NpgsqlCommand(@"
                DELETE FROM transactions;
                DELETE FROM accounts;", connection);
            await cmdClear.ExecuteNonQueryAsync();

            // Создание тестового аккаунта
            using var cmdInsert = new NpgsqlCommand(@"
                INSERT INTO accounts (accountid, accountOwner, balance) VALUES 
                (1,'Test User', 1000.00);", connection);
            await cmdInsert.ExecuteNonQueryAsync();
        }

        // === Демонстрация 1: Потерянное обновление ===

        public async Task<object> DemoLostUpdateProblem()
        {
            try
            {
                await InitializeTestDataAsync();

                // Запускаем две параллельные операции
                var task1 = UpdateBalanceUnsafeAsync(100, "Операция 1 (пополнение)");
                var task2 = UpdateBalanceUnsafeAsync(-50, "Операция 2 (списание)");

                await Task.WhenAll(task1, task2);

                var finalBalance = await GetCurrentBalanceAsync();

                return new
                {
                    Message = "Демонстрация Lost Update",
                    ExpectedBalance = 1050,
                    ActualBalance = finalBalance,
                    IsProblem = Math.Abs(finalBalance - 1050) > 0.01m,
                    Explanation = Math.Abs(finalBalance - 1050) > 0.01m
                        ? "ПРОБЛЕМА: Lost Update! Обе операции прочитали старый баланс"
                        : "Баланс корректен"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        public async Task<object> DemoLostUpdateSolution()
        {
            try
            {
                await InitializeTestDataAsync();

                var task1 = UpdateBalanceSafeAsync(100, "Операция 1 (пополнение)");
                var task2 = UpdateBalanceSafeAsync(-50, "Операция 2 (списание)");

                await Task.WhenAll(task1, task2);

                var finalBalance = await GetCurrentBalanceAsync();

                return new
                {
                    Message = "Решение Lost Update",
                    ExpectedBalance = 1050,
                    ActualBalance = finalBalance,
                    IsCorrect = Math.Abs(finalBalance - 1050) < 0.01m,
                    Explanation = "FOR UPDATE блокирует строку"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        private async Task UpdateBalanceUnsafeAsync(decimal amount, string operationName)
        {
            using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            try
            {
                using var cmdSelect = new NpgsqlCommand(
                    "SELECT balance FROM accounts WHERE accountID = 1",
                    connection);

                var result = await cmdSelect.ExecuteScalarAsync();
                var currentBalance = (decimal)result;

                await Task.Delay(100); // Имитируем задержку

                var newBalance = currentBalance + amount;
                using var cmdUpdate = new NpgsqlCommand(
                    "UPDATE accounts SET balance = @newBalance WHERE accountID = 1",
                    connection);
                cmdUpdate.Parameters.AddWithValue("@newBalance", newBalance);
                await cmdUpdate.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{operationName}: Ошибка - {ex.Message}");
            }
        }

        private async Task UpdateBalanceSafeAsync(decimal amount, string operationName)
        {
            using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            using var transaction = await connection.BeginTransactionAsync();

            try
            {
                using var cmdSelect = new NpgsqlCommand(
                    "SELECT balance FROM accounts WHERE accountID = 1 FOR UPDATE",
                    connection, transaction);

                var result = await cmdSelect.ExecuteScalarAsync();
                var currentBalance = (decimal)result;

                await Task.Delay(100);

                var newBalance = currentBalance + amount;
                using var cmdUpdate = new NpgsqlCommand(
                    "UPDATE accounts SET balance = @newBalance WHERE accountID = 1",
                    connection, transaction);
                cmdUpdate.Parameters.AddWithValue("@newBalance", newBalance);
                await cmdUpdate.ExecuteNonQueryAsync();

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"{operationName}: Ошибка - {ex.Message}");
            }
        }

        // === Демонстрация 2: Грязное чтение ===

        public async Task<object> DemoDirtyReadProblem()
        {
            try
            {
                await InitializeTestDataAsync();

                using var connection = new NpgsqlConnection(_connectionString);
                await connection.OpenAsync();

                using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadUncommitted);

                // Изменяем баланс
                using var cmdUpdate = new NpgsqlCommand(
                    "UPDATE accounts SET balance = 500.00 WHERE accountID = 1",
                    connection, transaction);
                await cmdUpdate.ExecuteNonQueryAsync();

                // Другая транзакция читает
                var readResult = await ReadBalanceAsync(IsolationLevel.ReadUncommitted);

                await transaction.RollbackAsync();

                return new
                {
                    Message = "Демонстрация Dirty Read",
                    ChangedBalance = 500.00m,
                    ReadBalance = readResult,
                    IsProblem = Math.Abs(readResult - 500.00m) < 0.01m,
                    Explanation = Math.Abs(readResult - 500.00m) < 0.01m
                        ? "ПРОБЛЕМА: Dirty Read! Прочитали незакоммиченные данные"
                        : "Dirty Read не произошел"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        public async Task<object> DemoDirtyReadSolution()
        {
            try
            {
                await InitializeTestDataAsync();

                using var connection = new NpgsqlConnection(_connectionString);
                await connection.OpenAsync();

                using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                using var cmdUpdate = new NpgsqlCommand(
                    "UPDATE accounts SET balance = 500.00 WHERE accountID = 1",
                    connection, transaction);
                await cmdUpdate.ExecuteNonQueryAsync();

                var readResult = await ReadBalanceAsync(IsolationLevel.ReadCommitted);

                await transaction.RollbackAsync();

                return new
                {
                    Message = "Решение Dirty Read",
                    ChangedBalance = 500.00m,
                    ReadBalance = readResult,
                    IsCorrect = Math.Abs(readResult - 1000.00m) < 0.01m,
                    Explanation = "Read Committed предотвращает чтение незакоммиченных данных"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        private async Task<decimal> ReadBalanceAsync(IsolationLevel isolationLevel)
        {
            using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            using var transaction = await connection.BeginTransactionAsync(isolationLevel);

            using var cmdSelect = new NpgsqlCommand(
                "SELECT balance FROM accounts WHERE accountID = 1",
                connection, transaction);

            return (decimal)await cmdSelect.ExecuteScalarAsync();
        }

        // === Демонстрация 3: Неповторяющееся чтение ===

        public async Task<object> DemoNonRepeatableReadProblem()
        {
            try
            {
                await InitializeTestDataAsync();

                // Транзакция 1 читает дважды
                var firstReadTask = Task.Run(async () =>
                {
                    using var connection = new NpgsqlConnection(_connectionString);
                    await connection.OpenAsync();

                    using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                    var cmd1 = new NpgsqlCommand(
                        "SELECT balance FROM accounts WHERE accountID = 1",
                        connection, transaction);
                    var first = (decimal)await cmd1.ExecuteScalarAsync();

                    await Task.Delay(1000);

                    var cmd2 = new NpgsqlCommand(
                        "SELECT balance FROM accounts WHERE accountID = 1",
                        connection, transaction);
                    var second = (decimal)await cmd2.ExecuteScalarAsync();

                    await transaction.CommitAsync();

                    return new { First = first, Second = second };
                });

                // Транзакция 2 изменяет между чтениями
                var updateTask = Task.Run(async () =>
                {
                    await Task.Delay(500);
                    using var connection = new NpgsqlConnection(_connectionString);
                    await connection.OpenAsync();

                    var cmd = new NpgsqlCommand(
                        "UPDATE accounts SET balance = 1500.00 WHERE accountID = 1",
                        connection);
                    await cmd.ExecuteNonQueryAsync();
                });

                await Task.WhenAll(firstReadTask, updateTask);
                var result = await firstReadTask;

                return new
                {
                    Message = "Демонстрация Non-Repeatable Read",
                    FirstRead = result.First,
                    SecondRead = result.Second,
                    IsProblem = Math.Abs(result.First - result.Second) > 0.01m,
                    Explanation = Math.Abs(result.First - result.Second) > 0.01m
                        ? "ПРОБЛЕМА: Non-Repeatable Read! Разные значения при повторном чтении"
                        : "Non-Repeatable Read не произошел"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        public async Task<object> DemoNonRepeatableReadSolution()
        {
            try
            {
                await InitializeTestDataAsync();

                var firstReadTask = Task.Run(async () =>
                {
                    using var connection = new NpgsqlConnection(_connectionString);
                    await connection.OpenAsync();

                    using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead);

                    var cmd1 = new NpgsqlCommand(
                        "SELECT balance FROM accounts WHERE accountID = 1",
                        connection, transaction);
                    var first = (decimal)await cmd1.ExecuteScalarAsync();

                    await Task.Delay(1000);

                    var cmd2 = new NpgsqlCommand(
                        "SELECT balance FROM accounts WHERE accountID = 1",
                        connection, transaction);
                    var second = (decimal)await cmd2.ExecuteScalarAsync();

                    await transaction.CommitAsync();

                    return new { First = first, Second = second };
                });

                var updateTask = Task.Run(async () =>
                {
                    await Task.Delay(500);
                    using var connection = new NpgsqlConnection(_connectionString);
                    await connection.OpenAsync();

                    var cmd = new NpgsqlCommand(
                        "UPDATE accounts SET balance = 1500.00 WHERE accountID = 1",
                        connection);
                    await cmd.ExecuteNonQueryAsync();
                });

                await Task.WhenAll(firstReadTask, updateTask);
                var result = await firstReadTask;

                return new
                {
                    Message = "Решение Non-Repeatable Read",
                    FirstRead = result.First,
                    SecondRead = result.Second,
                    IsCorrect = Math.Abs(result.First - result.Second) < 0.01m,
                    Explanation = "Repeatable Read гарантирует одинаковые значения при повторном чтении"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        // === Демонстрация 4: Фантомное чтение ===

        public async Task<object> DemoPhantomReadProblem()
        {
            try
            {
                await InitializePhantomReadDataAsync();

                using var connection = new NpgsqlConnection(_connectionString);
                await connection.OpenAsync();

                using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);

                // Первый запрос
                var cmd1 = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM accounts WHERE balance > 1000",
                    connection, transaction);
                var firstCount = (long)await cmd1.ExecuteScalarAsync();

                // Параллельно добавляем запись
                _ = Task.Run(async () =>
                {
                    await Task.Delay(500);
                    using var conn2 = new NpgsqlConnection(_connectionString);
                    await conn2.OpenAsync();
                    var insertCmd = new NpgsqlCommand(
                        "INSERT INTO accounts (accountOwner, balance) VALUES ('User4', 4000.00)",
                        conn2);
                    await insertCmd.ExecuteNonQueryAsync();
                });

                await Task.Delay(1000);

                // Второй запрос
                var cmd2 = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM accounts WHERE balance > 1000",
                    connection, transaction);
                var secondCount = (long)await cmd2.ExecuteScalarAsync();

                await transaction.CommitAsync();

                return new
                {
                    Message = "Демонстрация Phantom Read",
                    FirstCount = firstCount,
                    SecondCount = secondCount,
                    IsProblem = firstCount != secondCount,
                    Explanation = firstCount != secondCount
                        ? "ПРОБЛЕМА: Phantom Read! Появились новые записи"
                        : "Phantom Read не произошел"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        public async Task<object> DemoPhantomReadSolution()
        {
            try
            {
                await InitializePhantomReadDataAsync();

                using var connection = new NpgsqlConnection(_connectionString);
                await connection.OpenAsync();

                using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable);

                var cmd1 = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM accounts WHERE balance > 1000",
                    connection, transaction);
                var firstCount = (long)await cmd1.ExecuteScalarAsync();

                // Пытаемся добавить параллельно
                try
                {
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(500);
                        using var conn2 = new NpgsqlConnection(_connectionString);
                        await conn2.OpenAsync();
                        var insertCmd = new NpgsqlCommand(
                            "INSERT INTO accounts (accountOwner, balance) VALUES ('User5', 3500.00)",
                            conn2);
                        await insertCmd.ExecuteNonQueryAsync();
                    });
                }
                catch { }

                await Task.Delay(1000);

                var cmd2 = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM accounts WHERE balance > 1000",
                    connection, transaction);
                var secondCount = (long)await cmd2.ExecuteScalarAsync();

                await transaction.CommitAsync();

                return new
                {
                    Message = "Решение Phantom Read",
                    FirstCount = firstCount,
                    SecondCount = secondCount,
                    IsCorrect = firstCount == secondCount,
                    Explanation = "Serializable предотвращает фантомное чтение"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        private async Task InitializePhantomReadDataAsync()
        {
            using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            // Очистка
            using var cmdClear = new NpgsqlCommand(@"
                DELETE FROM transactions;
                DELETE FROM accounts;", connection);
            await cmdClear.ExecuteNonQueryAsync();

            // Создание тестовых данных
            using var cmdInsert = new NpgsqlCommand(@"
                INSERT INTO accounts (accountid, accountOwner, balance) VALUES 
                (1,'User1', 800.00),
                (2,'User2', 1200.00),
                (3,'User3', 900.00);", connection);
            await cmdInsert.ExecuteNonQueryAsync();
        }

        private async Task<decimal> GetCurrentBalanceAsync()
        {
            using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync();

            using var cmd = new NpgsqlCommand(
                "SELECT balance FROM accounts WHERE accountID = 1",
                connection);

            var result = await cmd.ExecuteScalarAsync();
            return (decimal)result;
        }
    }
}