using CohesiveRP.Common.Exceptions;
using CohesiveRP.Core.WebApi.RequestDtos.Characters;
using CohesiveRP.Core.WebApi.RequestDtos.Characters.CharacterSheetInstances;
using CohesiveRP.Core.WebApi.ResponseDtos.Characters;
using CohesiveRP.Core.WebApi.Workflows.Characters.Abstractions;
using CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets;
using CohesiveRP.Core.WebApi.Workflows.Characters.CharacterSheets.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace CohesiveRP.Storage.WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CharactersController : ControllerBase
    {
        private IGetAllCharactersWorkflow getAllCharactersWorkflow;
        private IGetCharacterByIdWorkflow getCharacterByIdWorkflow;
        private IImportNewCharacterWorkflow importNewCharacterWorkflow;
        private IUpdateCharacterWorkflow updateCharacterWorkflow;
        private IGetCharacterLinksWorkflow getCharacterLinksWorkflow;
        private IUpdateCharacterLinksWorkflow updateCharacterLinksWorkflow;
        private IDeleteCharacterWorkflow deleteCharacterWorkflow;
        private IGetCharacterSheetWorkflow getCharacterSheetWorkflow;
        private IAddCharacterSheetWorkflow addCharacterSheetWorkflow;
        private IUpdateCharacterSheetWorkflow updateCharacterSheetWorkflow;
        private IRegenerateCharacterSheetWorkflow regenerateCharacterSheetWorkflow;
        private IExportCharacterCardWorkflow exportCharacterCardWorkflow;
        private IDeleteCharacterAvatarWorkflow deleteCharacterAvatarWorkflow;
        
        private IGetCharacterSheetInstanceWorkflow getCharacterSheetInstanceWorkflow;
        private IUpdateCharacterSheetInstanceWorkflow updateCharacterSheetInstanceWorkflow;
        private IGetCharacterRelationshipsWorkflow getCharacterRelationshipsWorkflow;
        private IUpdateCharacterRelationshipWorkflow updateCharacterRelationshipWorkflow;
        private IDeleteCharacterRelationshipWorkflow deleteCharacterRelationshipWorkflow;

        public CharactersController(
            IGetAllCharactersWorkflow getAllCharactersWorkflow,
            IGetCharacterByIdWorkflow getCharacterByIdWorkflow,
            IUpdateCharacterWorkflow updateCharacterWorkflow,
            IGetCharacterLinksWorkflow getCharacterLinksWorkflow,
            IUpdateCharacterLinksWorkflow updateCharacterLinksWorkflow,
            IDeleteCharacterWorkflow deleteCharacterWorkflow,
            IImportNewCharacterWorkflow importNewCharacterWorkflow,
            IGetCharacterSheetWorkflow getCharacterSheetWorkflow,
            IAddCharacterSheetWorkflow addCharacterSheetWorkflow,
            IUpdateCharacterSheetWorkflow updateCharacterSheetWorkflow,
            IRegenerateCharacterSheetWorkflow regenerateCharacterSheetWorkflow,
            IExportCharacterCardWorkflow exportCharacterCardWorkflow,
            IDeleteCharacterAvatarWorkflow deleteCharacterAvatarWorkflow,
            IGetCharacterSheetInstanceWorkflow getCharacterSheetInstanceWorkflow,
            IUpdateCharacterSheetInstanceWorkflow updateCharacterSheetInstanceWorkflow,
            IGetCharacterRelationshipsWorkflow getCharacterRelationshipsWorkflow,
            IUpdateCharacterRelationshipWorkflow updateCharacterRelationshipWorkflow,
            IDeleteCharacterRelationshipWorkflow deleteCharacterRelationshipWorkflow)
        {
            this.getAllCharactersWorkflow = getAllCharactersWorkflow;
            this.getCharacterByIdWorkflow = getCharacterByIdWorkflow;
            this.importNewCharacterWorkflow = importNewCharacterWorkflow;
            this.updateCharacterWorkflow = updateCharacterWorkflow;
            this.getCharacterLinksWorkflow = getCharacterLinksWorkflow;
            this.updateCharacterLinksWorkflow = updateCharacterLinksWorkflow;
            this.deleteCharacterWorkflow = deleteCharacterWorkflow;
            this.getCharacterSheetWorkflow = getCharacterSheetWorkflow;
            this.addCharacterSheetWorkflow = addCharacterSheetWorkflow;
            this.updateCharacterSheetWorkflow = updateCharacterSheetWorkflow;
            this.regenerateCharacterSheetWorkflow = regenerateCharacterSheetWorkflow;
            this.exportCharacterCardWorkflow = exportCharacterCardWorkflow;
            this.deleteCharacterAvatarWorkflow = deleteCharacterAvatarWorkflow;
            this.getCharacterSheetInstanceWorkflow = getCharacterSheetInstanceWorkflow;
            this.updateCharacterSheetInstanceWorkflow = updateCharacterSheetInstanceWorkflow;
            this.getCharacterRelationshipsWorkflow = getCharacterRelationshipsWorkflow;
            this.updateCharacterRelationshipWorkflow = updateCharacterRelationshipWorkflow;
            this.deleteCharacterRelationshipWorkflow = deleteCharacterRelationshipWorkflow;
        }

        [HttpGet]
        [Route("imateapot")]
        public async Task<IActionResult> GetImateapot() => new JsonResult("You're a teapot.");

        [HttpGet]
        public async Task<IActionResult> GetAllCharacters()
        {
            return new JsonResult(await getAllCharactersWorkflow.GetAllCharactersAsync());
        }

        [HttpGet]
        [Route("{characterId}")]
        public async Task<IActionResult> GetCharacterById(string characterId)
        {
            return new JsonResult(await getCharacterByIdWorkflow.GetCharacterByIdAsync(characterId));
        }

        [HttpPut]
        [Route("{characterId}")]
        public async Task<IActionResult> UpdateCharacter(UpdateCharacterRequestDto requestDto)
        {
            return new JsonResult(await updateCharacterWorkflow.UpdateCharacterAsync(requestDto));
        }

        [HttpGet]
        [Route("{characterId}/linkedcharacters")]
        public async Task<IActionResult> GetCharacterLinks(string characterId)
        {
            return new JsonResult(await getCharacterLinksWorkflow.GetCharacterLinksAsync(characterId));
        }

        [HttpPut]
        [Route("{characterId}/linkedcharacters")]
        public async Task<IActionResult> UpdateCharacterLinks(string characterId, UpdateCharacterLinksRequestDto requestDto)
        {
            return new JsonResult(await updateCharacterLinksWorkflow.UpdateCharacterLinksAsync(characterId, requestDto));
        }

        [HttpDelete]
        [Route("{characterId}")]
        public async Task<IActionResult> DeleteCharacter(string characterId)
        {
            return new JsonResult(await deleteCharacterWorkflow.DeleteCharacterAsync(characterId));
        }

        [HttpPost]
        public async Task<IActionResult> ImportNewCharacter([FromForm] ImportNewCharacterRequestDto requestDto)
        {
            return new JsonResult(await importNewCharacterWorkflow.ImportNewCharacterAsync(requestDto));
        }

        // ---------- Character Sheet ----------

        [HttpGet]
        [Route("{characterId}/charactersheet")]
        public async Task<IActionResult> GetCharacterSheetByCharacterId(string characterId)
        {
            return new JsonResult(await getCharacterSheetWorkflow.GetCharacterSheetByCharacterIdAsync(characterId));
        }

        [HttpGet]
        [Route("personaCharacterSheet/{personaId}")]
        public async Task<IActionResult> GetCharacterSheetByPersonaId(string personaId)
        {
            return new JsonResult(await getCharacterSheetWorkflow.GetCharacterSheetByPersonaIdAsync(personaId));
        }

        [HttpPost]
        [Route("{characterId}/charactersheet")]
        public async Task<IActionResult> CreateCharacterSheet(AddCharacterSheetRequestDto requestDto)
        {
            return new JsonResult(await addCharacterSheetWorkflow.AddCharacterSheetAsync(requestDto));
        }

        [HttpPost]
        [Route("{characterId}/charactersheet/{characterSheetId}/regenerate")]
        public async Task<IActionResult> RegenerateCharacterSheet(RegenerateCharacterSheetRequestDto requestDto)
        {
            return new JsonResult(await regenerateCharacterSheetWorkflow.RegenerateCharacterSheetAsync(requestDto));
        }

        [HttpPost]
        [Route("personaCharacterSheet/{personaId}/regenerate")]
        public async Task<IActionResult> RegeneratePersonaCharacterSheet(RegenerateCharacterSheetRequestDto requestDto)
        {
            return new JsonResult(await regenerateCharacterSheetWorkflow.RegenerateCharacterSheetAsync(requestDto));
        }

        [HttpPut]
        [Route("{characterId}/charactersheet/{characterSheetId}")]
        public async Task<IActionResult> UpdateCharacterSheet(UpdateCharacterSheetRequestDto requestDto)
        {
            return new JsonResult(await updateCharacterSheetWorkflow.UpdateCharacterSheetAsync(requestDto));
        }

        // ---------- Character Sheet Instance ----------
        [HttpGet]
        [Route("{characterId}/chats/{chatId}/charactersheetinstance")]
        public async Task<IActionResult> GetCharacterSheetInstancesByChatId(string characterId, string chatId)
        {
            return new JsonResult(await getCharacterSheetInstanceWorkflow.GetCharacterSheetInstancesByChatId(chatId, characterId));
        }

        [HttpGet]
        [Route("{characterId}/chats/{chatId}/charactersheetinstance/relationships")]
        public async Task<IActionResult> GetCharacterRelationships(string characterId, string chatId)
        {
            return new JsonResult(await getCharacterRelationshipsWorkflow.GetCharacterRelationshipsAsync(chatId, characterId));
        }

        [HttpPut]
        [Route("{characterId}/chats/{chatId}/charactersheetinstance/relationships")]
        public async Task<IActionResult> UpdateCharacterRelationship(UpdateCharacterRelationshipRequestDto requestDto)
        {
            return new JsonResult(await updateCharacterRelationshipWorkflow.UpdateCharacterRelationshipAsync(requestDto));
        }

        [HttpDelete]
        [Route("{characterId}/chats/{chatId}/charactersheetinstance/relationships")]
        public async Task<IActionResult> DeleteCharacterRelationship([FromRoute] string characterId, [FromRoute] string chatId, [FromQuery] string targetCharacterId, [FromQuery] string targetPersonaId)
        {
            return new JsonResult(await deleteCharacterRelationshipWorkflow.DeleteCharacterRelationshipAsync(chatId, characterId, targetCharacterId, targetPersonaId));
        }

        [HttpPut]
        [Route("{characterId}/chats/{chatId}/charactersheetinstances/{characterSheetInstanceId}")]
        public async Task<IActionResult> UpdateCharacterSheetInstance(UpdateCharacterSheetInstanceRequestDto requestDto)
        {
            return new JsonResult(await updateCharacterSheetInstanceWorkflow.UpdateCharacterSheetInstanceAsync(requestDto));
        }

        // ---------- Character Card ----------

        [HttpGet]
        [Route("{characterId}/exportCharacterCard")]
        public async Task<IActionResult> ExportCharacterCard(string characterId)
        {
            var result = await exportCharacterCardWorkflow.ExportCharacterCard(characterId);
            if (result is WebApiException exception)
            {
                return StatusCode((int)exception.HttpResultCode, exception.Message);
            }

            if (result is ExportCRPV1ResponseDto dto)
            {
                return File(dto.Image, "image/png", $"{characterId}.png");
            }

            return StatusCode(500, "Unexpected error during export.");
        }

        //[HttpPost]
        //[Route("{characterId}/importCharacterCard")]
        //public async Task<IActionResult> ImportCharacterCard([FromRoute] string characterId, [FromForm] ImportNewCharacterRequestDto requestDto)
        //{
        //    return new JsonResult(await importCharacterCardWorkflow.ImportCharacterAsync(characterId, requestDto));
        //}

        // Avatars
        [HttpDelete]
        [Route("{characterId}/avatars/{avatarFileName}")]
        public async Task<IActionResult> DeleteCharacterAvatar([FromRoute] string characterId, [FromRoute] string avatarFileName)
        {
            return new JsonResult(await deleteCharacterAvatarWorkflow.DeleteCharacterAvatarAsync(characterId, avatarFileName));
        }
    }
}
