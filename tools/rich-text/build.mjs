import { build } from "esbuild";
import { readFile, writeFile } from "node:fs/promises";
import { join, resolve } from "node:path";

const output = "../../src/Blazor/Reporting.Designer.Blazor/wwwroot/lib/prosemirror";
const result = await build({
    stdin: {
        contents: `
            export {Schema, Slice, Fragment} from "prosemirror-model";
            export {EditorState, NodeSelection, TextSelection} from "prosemirror-state";
            export {EditorView} from "prosemirror-view";
            export {baseKeymap} from "prosemirror-commands";
            export {history, undo, redo, undoDepth, redoDepth} from "prosemirror-history";
            export {keymap} from "prosemirror-keymap";`,
        resolveDir: process.cwd()
    },
    bundle: true, minify: true, format: "esm", metafile: true,
    outfile: join(output, "editor.js"),
    banner: { js: "/*! ProseMirror and dependencies. See licenses.txt. Built with tools/rich-text. */" }
});
const modules = new Set(Object.keys(result.metafile.inputs)
    .filter(path => path.startsWith("node_modules/")).map(path => path.split("/")[1]));
const licenses = [];
for (const name of [...modules].sort()) {
    const dir = resolve("node_modules", name);
    const info = JSON.parse(await readFile(join(dir, "package.json")));
    const license = await readFile(join(dir, "LICENSE"), "utf8");
    licenses.push(name + " " + info.version + "\n" + license.trim());
}
await writeFile(join(output, "licenses.txt"), licenses.join("\n\n") + "\n");
