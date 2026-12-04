// Mirrors the backend ReplacePromptBasicPlaceholders: {{char}}, {{character}} and {{user}}, any casing.
const CHARACTER_MACRO = /\{\{(?:char|character)\}\}/gi;
const USER_MACRO = /\{\{user\}\}/gi;

export function resolveMacros(text: string, characterName: string, userName: string): string {
  return text.trim().replace(USER_MACRO, () => userName).replace(CHARACTER_MACRO, () => characterName);
}

// Whitespace and quote style don't matter when comparing two texts.
export function normalizeForComparison(text: string): string {
  return text.replace(/[\u201C\u201D\u201E\u201F\u00AB\u00BB]/g, '"').replace(/\s+/g, " ").trim();
}
