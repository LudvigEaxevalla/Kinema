var axes = new Axes((-5, 5, 1), (-2, 2, 1));
Play(Create(axes));

var wave = axes.Plot(x => 1.5 * Math.Sin(x), color: Blue);
Play(Create(wave));

var position = new ValueTracker(-4);
var live = Always(() => axes.TangentLine(wave.Function, position.Value, 3, Red));
Play(FadeIn(live).Duration(0.5));

var live2 = Always(() => new Dot(axes.C2P(position.Value, wave.Function(position.Value)), 0.12, Yellow));
Play(FadeIn(live2).Duration(0.5));
Play(position.Animate.SetValue(4).Duration(5));
Wait();

// ---- Visual graph for Kinema Studio. Delete these two lines to keep only the code. ----
// kinema-graph c3bc19c471f0 nZbLjpswFIZfpTqrjkQjzB0v+wSj7qpqFm5wEncYG4GTQKO8e2Uu4biDGTQ7lJzv/88VcYMLrxuhJFDigVQFb4D+uoEogIIk4IHuKg4UGs1qDR5cWHk2Mbf73ZvCgjmMtbwBD1qgceZBB5REAYKg84HCNwN0BCgEgGTCWaYqlTFrgYYR0pHszfx7ZReOU4EDUCC7+Esj5Nf2CTzYq1LVQOF7eebYIpot9jVnmo8mgb9cWbwcn0SO+GSO1zXbv/J6AEga9VWESfaoolKN0KbzuJL+ybQowmmns+yxZtWpUkKO/YnyQTkmyXJK2cwWU1PTOOmhILGG04i/JszfkQD18CcvS3XF6eSoSiaP/JFLOMiGxJItuTzqE1AIkeoPXmBJ4qMdKq+sG7eI+GScf+poOSHLZJJ/BKK1PbCCCzOJFmieYAC06Kfl72Ir33AZJkG2hcZ7qM5T/0hsW0/L0EcPQrYMWs8rE5NK9t92vnhQCvk6HPahVm/TzZrnZyGBgjobWKvHGarh9/6cjeGEEQvTJy4fXIQ4IS3KbYYh9fuPRUVur9jtFTq94hUvd4bpWjvCTVh/sxaXbOJai0mdTIZT1Bvryj9XV/7JunJnXZmTGV4KjonlboysYLF7qYYXwvJW9ZoOu2DFrv/T5Reu+PluP4y987MnZ/utXKh7cBb1zm7lRoe3E7J78cavCLrt++L+Dw==
