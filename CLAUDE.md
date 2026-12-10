# Working on Cradle

Andrew writes the lesson code; Codex reviews it. Do not implement or rewrite lesson code unless Andrew asks.
Develop the articles together in Andrew's voice. In published prose, “we” means Andrew and the reader;
use “I” for Andrew’s choices, explanations, and other author-only work. Every lesson extends the same
executable, with GPU use from lesson 1.

If `CLAUDE.local.md` exists, read it for local working context. That file is ignored by Git and must not be
committed. Keep machine-specific paths and private editorial material out of tracked files.

The prologue and lessons 1–5 are published. Lesson 5 adds BytePairCodec: learn a byte-level BPE vocabulary
and ordered merge rules, encode fresh text, and decode the resulting IDs. Program demonstrates a paragraph
round trip on the CPU; GPU runtime, matrix operations and kernels remain available for later lessons.
The accepted article is in `articles/05-tokens-in/`, with seven diagrams and tests introduced during extraction.
`lesson-05` is its runnable code snapshot. Lesson 6 loads a model's vocabulary and tokenizer rules;
embeddings follows in lesson 7. The planned sequence now contains 19 numbered lessons.
See [README.md](README.md) for the layout. The local `experiments/` directory is ignored; its programs
are feasibility references, not the lesson implementation.
