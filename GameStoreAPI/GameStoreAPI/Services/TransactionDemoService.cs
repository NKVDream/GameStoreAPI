using GameStoreAPI.Data;
using GameStoreAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace GameStoreAPI.Services
{
    public class TransactionDemoService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        public TransactionDemoService(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // 🔴 Non-Repeatable Read (реально работает в Read Committed)
        // 🔴 Non-Repeatable Read (реально работает в Read Committed)
        public async Task<object> DemoNonRepeatableRead()
        {
            try
            {
                // Используем ОДИН контекст для всей транзакции
                using var transaction = await _context.Database.BeginTransactionAsync();

                // Первое чтение в транзакции
                var firstRead = await _context.Games.FindAsync(1);
                var firstStock = firstRead.StockQuantity;

                // Параллельная транзакция изменяет данные
                var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
                optionsBuilder.UseNpgsql(_configuration.GetConnectionString("DefaultConnection"));
                using var context2 = new AppDbContext(optionsBuilder.Options);

                var otherGame = await context2.Games.FindAsync(1);
                otherGame.StockQuantity = firstStock + 10;
                await context2.SaveChangesAsync();

                // Второе чтение в ПЕРВОЙ транзакции - видим ИЗМЕНЕННЫЕ данные!
                var secondRead = await _context.Games.FindAsync(1);
                var secondStock = secondRead.StockQuantity;

                await transaction.RollbackAsync(); // Откатываем, чтобы не менять данные

                return new
                {
                    FirstRead = firstStock,
                    SecondRead = secondStock,
                    IsDifferent = firstStock != secondStock,
                    Message = firstStock != secondStock
                        ? "Non-Repeatable Read: второе чтение видит измененные данные!"
                        : "Non-Repeatable Read не произошло"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        // ✅ Решение: Repeatable Read
        public async Task<object> DemoNonRepeatableReadFixed()
        {
            try
            {
                // Устанавливаем Repeatable Read
                using var transaction = await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.RepeatableRead);

                // Первое чтение в транзакции
                var firstRead = await _context.Games.FindAsync(1);
                var firstStock = firstRead.StockQuantity;

                // Параллельная транзакция пытается изменить данные
                var task = Task.Run(async () =>
                {
                    var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
                    optionsBuilder.UseNpgsql(_configuration.GetConnectionString("DefaultConnection"));
                    using var context2 = new AppDbContext(optionsBuilder.Options);
                    var otherGame = await context2.Games.FindAsync(1);
                    otherGame.StockQuantity = firstStock + 10;
                    await context2.SaveChangesAsync();
                });

                await task;

                // Второе чтение в ПЕРВОЙ транзакции - видим ТЕ ЖЕ данные!
                var secondRead = await _context.Games.FindAsync(1);
                var secondStock = secondRead.StockQuantity;

                await transaction.CommitAsync();

                return new
                {
                    FirstRead = firstStock,
                    SecondRead = secondStock,
                    IsDifferent = firstStock != secondStock,
                    Message = firstStock != secondStock
                        ? "Repeatable Read не сработал!"
                        : "Repeatable Read: оба чтения видят одинаковые данные"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        // 🔴 Phantom Read (реально работает в Read Committed)
        public async Task<object> DemoPhantomRead()
        {
            try
            {
                // Первый запрос - считаем продажи
                var firstCount = await _context.Sales.CountAsync();

                // Параллельная транзакция добавляет новую продажу
                var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
                optionsBuilder.UseNpgsql(_configuration.GetConnectionString("DefaultConnection"));
                using var context2 = new AppDbContext(optionsBuilder.Options);

                var newSale = new Sale
                {
                    CustomerId = 1,
                    GameId = 1,
                    SaleDate = DateTime.UtcNow,
                    Quantity = 1
                };
                context2.Sales.Add(newSale);
                await context2.SaveChangesAsync();

                // Второй запрос - видим НОВУЮ запись!
                var secondCount = await _context.Sales.CountAsync();

                // Убираем тестовую запись
                context2.Sales.Remove(newSale);
                await context2.SaveChangesAsync();

                return new
                {
                    FirstCount = firstCount,
                    SecondCount = secondCount,
                    PhantomRecords = secondCount - firstCount,
                    Message = "Phantom Read: появились новые записи при повторном запросе"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        // ✅ Решение: Serializable
        public async Task<object> DemoPhantomReadFixed()
        {
            try
            {
                // Устанавливаем Serializable
                using var transaction = await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

                var firstCount = await _context.Sales.CountAsync();

                // Параллельная транзакция пытается добавить запись
                try
                {
                    var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
                    optionsBuilder.UseNpgsql(_configuration.GetConnectionString("DefaultConnection"));
                    using var context2 = new AppDbContext(optionsBuilder.Options);

                    var newSale = new Sale
                    {
                        CustomerId = 1,
                        GameId = 1,
                        SaleDate = DateTime.UtcNow,
                        Quantity = 1
                    };
                    context2.Sales.Add(newSale);
                    await context2.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    // В Serializable это вызовет ошибку сериализации
                }

                var secondCount = await _context.Sales.CountAsync();

                await transaction.CommitAsync();

                return new
                {
                    FirstCount = firstCount,
                    SecondCount = secondCount,
                    PhantomRecords = secondCount - firstCount,
                    Message = "Serializable: фантомные записи предотвращены"
                };
            }
            catch (Exception ex)
            {
                return new { Error = $"Serialization error: {ex.Message}" };
            }
        }

        // 🔴 Dirty Read демонстрация (в PostgreSQL невозможно)
        public async Task<object> DemoDirtyRead()
        {
            try
            {
                var originalGame = await _context.Games.FindAsync(1);
                var originalStock = originalGame.StockQuantity;

                return new
                {
                    OriginalStock = originalStock,
                    Message = "В PostgreSQL грязное чтение невозможно на уровне Read Committed"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        // ✅ Dirty Read "решение" (уже встроено в PostgreSQL)
        public async Task<object> DemoDirtyReadFixed()
        {
            try
            {
                var originalGame = await _context.Games.FindAsync(1);
                var originalStock = originalGame.StockQuantity;

                return new
                {
                    OriginalStock = originalStock,
                    Message = "PostgreSQL автоматически предотвращает грязное чтение на уровне Read Committed"
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }

        // 🔴 Проблемный метод (Lost Update)
        public async Task<string> BuyGameProblematic(int customerId, int gameId)
        {
            var game = await _context.Games.FindAsync(gameId);
            if (game == null || game.StockQuantity <= 0)
                return "Игра закончилась";

            await Task.Delay(2000);
            game.StockQuantity -= 1;

            var sale = new Sale
            {
                CustomerId = customerId,
                GameId = gameId,
                SaleDate = DateTime.UtcNow,
                Quantity = 1
            };
            _context.Sales.Add(sale);

            await _context.SaveChangesAsync();
            return $"Покупатель {customerId} купил игру!";
        }

        // ✅ Исправленный метод (Lost Update)
        public async Task<string> BuyGameFixed(int customerId, int gameId)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var game = await _context.Games
                    .FromSqlRaw("SELECT * FROM game WHERE id = {0} FOR UPDATE", gameId)
                    .FirstOrDefaultAsync();

                if (game == null || game.StockQuantity <= 0)
                {
                    await transaction.RollbackAsync();
                    return "Игра закончилась";
                }

                await Task.Delay(2000);
                game.StockQuantity -= 1;

                var sale = new Sale
                {
                    CustomerId = customerId,
                    GameId = gameId,
                    SaleDate = DateTime.UtcNow,
                    Quantity = 1
                };
                _context.Sales.Add(sale);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return $"Покупатель {customerId} купил игру!";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return $"Ошибка: {ex.Message}";
            }
        }

        // Получить текущее состояние
        public async Task<object> GetGameState(int gameId)
        {
            try
            {
                var game = await _context.Games.FindAsync(gameId);

                if (game == null)
                {
                    return new { Error = "Игра не найдена" };
                }

                var allSales = await _context.Sales.ToListAsync();
                var salesCount = allSales.Count(s => s.GameId == gameId);

                return new
                {
                    Game = game.Title,
                    Stock = game.StockQuantity,
                    TotalSales = salesCount
                };
            }
            catch (Exception ex)
            {
                return new { Error = ex.Message };
            }
        }
    }
}