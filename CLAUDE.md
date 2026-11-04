# Working on Cradle

Andrew writes the lesson code; Codex reviews it. Do not implement or rewrite lesson code unless Andrew asks.
Develop the articles together in Andrew's voice. In published prose, “we” means Andrew and the reader;
use “I” for Andrew’s choices, explanations, and other author-only work. Every lesson extends the same
executable, with GPU use from lesson 1.

If `CLAUDE.local.md` exists, read it for local working context. That file is ignored by Git and must not be
committed. Keep machine-specific paths and private editorial material out of tracked files.

The prologue and lessons 1–4 are published. Lesson 4's code adds Matrix.GetRow, a CPU softmax reference,
and a row-wise GPU softmax kernel with maximum subtraction and a numerical regression test. The accepted
article is in `articles/04-softmax/`, with six diagrams. Program now demonstrates ordinary and large-score
softmax; MultiplyMatrices remains in the shared Kernels class for later use. The article explains this
Program cleanup and kernel extraction.
See [README.md](README.md) for the layout. The local `experiments/` directory is ignored; its programs
are feasibility references, not the lesson implementation.
