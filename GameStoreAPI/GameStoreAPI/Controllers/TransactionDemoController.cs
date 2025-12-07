using Microsoft.AspNetCore.Mvc;
using GameStoreAPI.Services;
namespace GameStoreAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TransactionDemoController : ControllerBase
    {
        private readonly TransactionDemoService _demoService;
        private readonly DatabaseService _dbService; // ← Добавляем

        public TransactionDemoController(
            TransactionDemoService demoService,
            DatabaseService dbService) // ← Добавляем
        {
            _demoService = demoService;
            _dbService = dbService; // ← Добавляем
        }

        // Существующие методы остаются
        [HttpPost("problem")]
        public async Task<IActionResult> ProblematicPurchase(int customerId, int gameId)
        {
            var result = await _demoService.BuyGameProblematic(customerId, gameId);
            var state = await _demoService.GetGameState(gameId);
            return Ok(new { result, state });
        }

        [HttpPost("fixed")]
        public async Task<IActionResult> FixedPurchase(int customerId, int gameId)
        {
            var result = await _demoService.BuyGameFixed(customerId, gameId);
            var state = await _demoService.GetGameState(gameId);
            return Ok(new { result, state });
        }

        [HttpGet("state/{gameId}")]
        public async Task<IActionResult> GetState(int gameId)
        {
            var state = await _demoService.GetGameState(gameId);
            return Ok(state);
        }

        // === НОВЫЕ ДЕМОНСТРАЦИИ ===

        [HttpGet("demo/lost-update/problem")]
        public async Task<IActionResult> DemoLostUpdateProblem()
        {
            var result = await _dbService.DemoLostUpdateProblem();
            return Ok(result);
        }

        [HttpGet("demo/lost-update/solution")]
        public async Task<IActionResult> DemoLostUpdateSolution()
        {
            var result = await _dbService.DemoLostUpdateSolution();
            return Ok(result);
        }

        [HttpGet("demo/dirty-read/problem")]
        public async Task<IActionResult> DemoDirtyReadProblem()
        {
            var result = await _dbService.DemoDirtyReadProblem();
            return Ok(result);
        }

        [HttpGet("demo/dirty-read/solution")]
        public async Task<IActionResult> DemoDirtyReadSolution()
        {
            var result = await _dbService.DemoDirtyReadSolution();
            return Ok(result);
        }

        [HttpGet("demo/non-repeatable-read/problem")]
        public async Task<IActionResult> DemoNonRepeatableReadProblem()
        {
            var result = await _dbService.DemoNonRepeatableReadProblem();
            return Ok(result);
        }

        [HttpGet("demo/non-repeatable-read/solution")]
        public async Task<IActionResult> DemoNonRepeatableReadSolution()
        {
            var result = await _dbService.DemoNonRepeatableReadSolution();
            return Ok(result);
        }

        [HttpGet("demo/phantom-read/problem")]
        public async Task<IActionResult> DemoPhantomReadProblem()
        {
            var result = await _dbService.DemoPhantomReadProblem();
            return Ok(result);
        }

        [HttpGet("demo/phantom-read/solution")]
        public async Task<IActionResult> DemoPhantomReadSolution()
        {
            var result = await _dbService.DemoPhantomReadSolution();
            return Ok(result);
        }
    }
}
/*
namespace GameStoreAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TransactionDemoController : ControllerBase
    {
        private readonly TransactionDemoService _demoService;

        public TransactionDemoController(TransactionDemoService demoService)
        {
            _demoService = demoService;
        }

        [HttpPost("problem")]
        public async Task<IActionResult> ProblematicPurchase(int customerId, int gameId)
        {
            var result = await _demoService.BuyGameProblematic(customerId, gameId);
            var state = await _demoService.GetGameState(gameId);
            return Ok(new { result, state });
        }

        [HttpPost("fixed")]
        public async Task<IActionResult> FixedPurchase(int customerId, int gameId)
        {
            var result = await _demoService.BuyGameFixed(customerId, gameId);
            var state = await _demoService.GetGameState(gameId);
            return Ok(new { result, state });
        }

        [HttpGet("state/{gameId}")]
        public async Task<IActionResult> GetState(int gameId)
        {
            var state = await _demoService.GetGameState(gameId);
            return Ok(state);
        }

        [HttpGet("dirty-read")]
        public async Task<IActionResult> DirtyRead()
        {
            var result = await _demoService.DemoDirtyRead(); // ← ИСПРАВЛЕНО
            return Ok(result);
        }

        [HttpGet("dirty-read-fixed")]
        public async Task<IActionResult> DirtyReadFixed()
        {
            var result = await _demoService.DemoDirtyReadFixed(); // ← ИСПРАВЛЕНО
            return Ok(result);
        }

        [HttpGet("non-repeatable-read")]
        public async Task<IActionResult> NonRepeatableRead()
        {
            var result = await _demoService.DemoNonRepeatableRead(); // ← ИСПРАВЛЕНО
            return Ok(result);
        }

        [HttpGet("non-repeatable-read-fixed")]
        public async Task<IActionResult> NonRepeatableReadFixed()
        {
            var result = await _demoService.DemoNonRepeatableReadFixed(); // ← ИСПРАВЛЕНО
            return Ok(result);
        }

        [HttpGet("phantom-read")]
        public async Task<IActionResult> PhantomRead()
        {
            var result = await _demoService.DemoPhantomRead(); // ← ИСПРАВЛЕНО
            return Ok(result);
        }

        [HttpGet("phantom-read-fixed")]
        public async Task<IActionResult> PhantomReadFixed()
        {
            var result = await _demoService.DemoPhantomReadFixed(); // ← ИСПРАВЛЕНО
            return Ok(result);
        }
    }
}
*/