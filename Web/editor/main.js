// Code editor for the web version: CodeMirror 6 with VS Code's Dark+ colors.
// Built into ../wwwroot/js/editor.js with `npm run build` (the built file is committed, so the site needs no npm).
import { EditorView, basicSetup } from "codemirror";
import { EditorState } from "@codemirror/state";
import { keymap } from "@codemirror/view";
import { indentWithTab } from "@codemirror/commands";
import { indentUnit, StreamLanguage } from "@codemirror/language";
import { python } from "@codemirror/lang-python";
import { javascript } from "@codemirror/lang-javascript";
import { cpp } from "@codemirror/lang-cpp";
import { csharp } from "@codemirror/legacy-modes/mode/clike";
import { vscodeDark } from "@uiw/codemirror-theme-vscode";

const languages = {
  python: () => python(),
  javascript: () => javascript(),
  c: () => cpp(),
  csharp: () => StreamLanguage.define(csharp),
};

const look = EditorView.theme({
  "&": { fontSize: "14px", height: "100%", backgroundColor: "#0F0F13" },
  ".cm-gutters": { backgroundColor: "#0F0F13", borderRight: "1px solid #26262E" },
  ".cm-scroller": { fontFamily: "'Cascadia Mono', Consolas, 'Courier New', monospace", lineHeight: "1.5" },
  ".cm-activeLine": { backgroundColor: "#1A1A20" },
  ".cm-activeLineGutter": { backgroundColor: "#1A1A20" },
}, { dark: true });

const editors = new Map();
let next = 1;

window.ecEditor = {
  /** Creates an editor inside `el`; `dotnet.invokeMethodAsync("Changed", text)` is called (debounced) on edits. */
  create(el, text, lang, readOnly, dotnet) {
    let timer = 0;
    const extensions = [
      basicSetup, vscodeDark, look,
      indentUnit.of("    "),
      EditorState.tabSize.of(4),
      keymap.of([indentWithTab]),
      EditorView.lineWrapping,
      EditorState.readOnly.of(!!readOnly),
      EditorView.editable.of(!readOnly),
      EditorView.contentAttributes.of({ autocapitalize: "off", autocorrect: "off", spellcheck: "false" }),
      EditorView.updateListener.of(u => {
        if (!u.docChanged || !dotnet) return;
        clearTimeout(timer);
        timer = setTimeout(() => dotnet.invokeMethodAsync("Changed", u.state.doc.toString()), 250);
      }),
    ];
    if (languages[lang]) extensions.push(languages[lang]());
    const view = new EditorView({ state: EditorState.create({ doc: text, extensions }), parent: el });
    const id = next++;
    editors.set(id, view);
    return id;
  },
  get(id) { return editors.get(id)?.state.doc.toString() ?? ""; },
  set(id, text) {
    const v = editors.get(id);
    if (v && v.state.doc.toString() !== text) v.dispatch({ changes: { from: 0, to: v.state.doc.length, insert: text } });
  },
  destroy(id) { editors.get(id)?.destroy(); editors.delete(id); },
};
