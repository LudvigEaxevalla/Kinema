# The visual editor

Press **Visual** in the toolbar to build a scene from nodes instead of typing it. Kinema turns the graph into C# as you work, and shows that code underneath.

## How a graph works

- The **white wire** is the order of events. It begins at **Start** and goes from step to step: draw this, wait, move that.
- The **coloured wires** say what a step works on. Join a Circle to the *Object* dot of a Draw step, and that circle is drawn.
- Every setting has a field on the node. Where there is a dot beside it, you can plug in a value instead.

Nodes that are faded aren't part of the animation yet. Connect them to the chain after Start.

## Adding and connecting

- **Right-click** (or press **Tab**) to add a node. Type to search: *circle*, *move*, *repeat*…
- **Drag from dot to dot** to connect. Let go on empty space to get a list of the nodes that fit.
- Select an object and add a step: the step is connected to that object and goes last in the chain.
- Pull a wire off its left-hand dot to disconnect it, or click the wire and press **Delete**.

## Changing values

- **Drag a number** sideways to change it while the preview follows. Hold Shift for small steps, Ctrl for big ones.
- **Click a number** to type. Formulas work too: `360 / 12` or `sin(0.5)`.
- **Positions** open a small picture of the stage to click on. `(0, 0)` is the centre.
- **Colours** can be picked, or typed as a name or `#ff8800`.
- **More settings** at the bottom of a node shows the less common ones.

## Doing more at once

| Node | What it does |
|---|---|
| At the same time | every branch plays together; *After* continues when all are done |
| Repeat | plays the steps on *Each time* again and again; *Index* counts 0, 1, 2… |
| For each in group | the same, once for every object in a group |
| If | chooses between two paths |
| Tracker + Change number | a number that changes over time |
| Keep updated | rebuilds an object on every frame, so it follows a tracker or another object |
| Wait for click, Repeat until click, Speaker notes | for [presenting](presenting) the scene step by step |
| C# code | your own code in the middle of a graph |

Examples › *Made with the visual editor* has a finished graph for each of these ideas.

## From graph to code

Press **Edit as code** when you want to carry on by hand. The graph stays in the file, and **Back to the graph's version** returns to it. That replaces what you typed; a copy is put under Examples › Earlier unsaved scenes.

> It only goes one way: a graph becomes code, but code you write yourself can't become a graph.

A saved scene is an ordinary `.cs` file with the graph stored in a comment on the last line. Delete that comment and only the code remains.

## Keys

| Key | Action |
|---|---|
| Tab or right-click | add a node |
| Delete | delete the selection (the steps around it are joined up again) |
| Ctrl+C / X / V / D | copy / cut / paste / duplicate |
| Ctrl+Z / Ctrl+Y | undo / redo |
| F2 or double-click the title | name a node; the name is used in the code |
| Wheel, right-drag | zoom, pan |
| F / Home | zoom to the selection / to everything |
