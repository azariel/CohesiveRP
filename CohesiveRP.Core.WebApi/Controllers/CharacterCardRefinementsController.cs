using CohesiveRP.Core.WebApi.Workflows.CharacterCardRefinements.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace CohesiveRP.Core.WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CharacterCardRefinementsController : ControllerBase
    {
        private IGetCharacterCardRefinementsWorkflow getCharacterCardRefinementsWorkflow;

        public CharacterCardRefinementsController(IGetCharacterCardRefinementsWorkflow getCharacterCardRefinementsWorkflow)
        {
            this.getCharacterCardRefinementsWorkflow = getCharacterCardRefinementsWorkflow;
        }

        // Refinement tasks (any status) of a character
        [HttpGet]
        public async Task<IActionResult> GetCharacterCardRefinements([FromQuery] string characterId)
        {
            return new JsonResult(await getCharacterCardRefinementsWorkflow.GetCharacterCardRefinementsAsync(characterId));
        }
    }
}
