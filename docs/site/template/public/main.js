// What DocFX's "modern" template asks for: the icons at the top right, and the colors of the code.
export default {
  iconLinks: [{ icon: "github", href: "https://github.com/Hosch250/Fibra", title: "GitHub" }],
  configureHljs: hljs => hljs.registerLanguage("csharp", withMarkup(hljs.getLanguage("csharp").rawDefinition)),
};

/** C# with markup in it. Without this, an apostrophe in a text such as "couldn't" would start a string. */
const withMarkup = csharp => hljs => {
  const language = csharp(hljs);
  const code = { keywords: language.keywords, contains: [...language.contains] };
  const braces = { begin: /\{/, end: /\}/, ...code };
  const text = { begin: />/, end: /<\/[\w.]*>/, endsParent: true, contains: [braces] };
  const element = {
    begin: /<(?!\/)[\w.]*/, end: /(?=\/?>)/, contains: [{ className: "attr", begin: /[\w-]+(?==)/ }, { className: "string", begin: /"/, end: /"/ }, braces],
    starts: { contains: [{ begin: /\/>/, endsParent: true }, text] },
  };
  text.contains.push(element);
  // Not the type arguments of UseState<int>, and not a comparison.
  const start = { ...element, begin: /(?<![\w)\]])<(?=[A-Za-z>])[\w.]*/ };
  code.contains.unshift(start);
  braces.contains = [braces, ...code.contains];
  return { ...language, contains: code.contains };
};
