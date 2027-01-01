// Live counterpart of the backend ChatMessageParserUtils (ParseMessage / ParseThinking), tags only.
// Keep the two in step.
const THINK_BLOCK = /<(think|thinking)>([\s\S]*?)(?:<\/\1>|$)/gi; // may still be open while streaming
const UNOPENED_THINK = /^((?:(?!<think)[\s\S])*?)<\/think(?:ing)?>/i;
const WRAPPER_TAGS = /<\/?message\s*>|<\/?p(?:\s[^<>]*)?>/gi;
const KNOWN_TAGS = ["<think>", "</think>", "<thinking>", "</thinking>", "<message>", "</message>", "<p>", "</p>"];

// Hides a tag cut in half by the stream, such as "</thi".
function trimPartialTag(text: string): string {
  const start = text.lastIndexOf("<");
  if (start === -1)
    return text;

  const tail = text.slice(start).toLowerCase();
  return KNOWN_TAGS.some((tag) => tag !== tail && tag.startsWith(tail)) ? text.slice(0, start) : text;
}

export function parseStreamedReply(raw: string | undefined) {
  const thinking: string[] = [];
  const keepThinking = (inner: string) => {
    thinking.push(inner.trim());
    return "";
  };

  const content = trimPartialTag(raw ?? "")
    .replace(UNOPENED_THINK, (_match, inner: string) => keepThinking(inner))
    .replace(THINK_BLOCK, (_match, _tag, inner: string) => keepThinking(inner))
    .replace(WRAPPER_TAGS, "")
    .trim();

  return { content: content || "...", thinkingContent: thinking.filter(Boolean).join("\n\n") };
}
