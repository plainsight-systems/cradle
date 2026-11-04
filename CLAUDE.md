# Working on Cradle

Andrew writes the lesson code; Codex reviews it. Do not implement or rewrite lesson code unless Andrew asks.
Develop the articles together in Andrew's voice. Every lesson extends the same executable, with GPU use from
lesson 1.

If `CLAUDE.local.md` exists, read it for local working context. That file is ignored by Git and must not be
committed. Keep machine-specific paths and private editorial material out of tracked files.

The prologue and lessons 1–3 are published. Lesson 4's code adds Matrix.GetRow, a CPU softmax reference,
and a row-wise GPU softmax kernel with maximum subtraction and a numerical regression test. Its article
remains to be written. Program now demonstrates ordinary and large-score softmax; MultiplyMatrices remains
in the shared Kernels class for later use. Explain this Program cleanup and kernel extraction in the article.
See [README.md](README.md) for the layout. The local `experiments/` directory is ignored; its programs
are feasibility references, not the lesson implementation.
