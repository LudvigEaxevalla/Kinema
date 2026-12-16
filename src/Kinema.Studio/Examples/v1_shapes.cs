var title = new Text("Made with nodes", 56, Yellow).MoveTo(V(0, 3));
Play(Write(title));

var circle = new Circle(1.1, Blue).SetFill(opacity: 0.3).MoveTo(V(-4, 0));
var square = new Square(2, Orange).SetFill(opacity: 0.3);
var star = new Star(5, 1.3, 0.4, Pink).SetFill(opacity: 0.5).MoveTo(V(4, 0));
Play(LaggedStart(0.3,
    Create(circle),
    GrowFromCenter(square),
    FadeIn(star)));
Wait(0.5);
Play(circle.Animate.MoveTo(V(-4, -1.5)));
Play(Rotate(square, 45 * Degrees));
Play(Indicate(star));
Wait();
FadeOutAll();

// ---- Visual graph for Kinema Studio. Delete these two lines to keep only the code. ----
// kinema-graph 14d75450f580 nZbLbuMgFEB/JbprWhn8iOPl7EftdjTqgiYkYUpgSsijE/nfR/iVi2OitrtIcO65L6xc4CjsXhoNFSWgzUrsofp9AbmCCjQFAu7jr4AK9o5bBwSOXB38nUtdk/4au15z4uxvnaFiJYEPqGjGCGi+aw6lUwLHaK9X8JOvxOwk3XbWZkBgL/95Ii+AwNIoY6GCX0IpcwIC3DMJmaWAkkivSSylXTaiM1RF3ubBshyLu/j0kSLBD3Xw1Foq5QWPae96yMgswbIMNeb9wO1IVtB0QsaQ6slyvRnJUPw8bHwYfVHSyVJSFP9Z6jccPe9LGVdSXE0nK11XSMqS6VHP0ajNRrit6JNLMAGKb26rKtGIrOC9bOFlflUS3DXELa7cxjYbgKgsi1A0uWJrvhJSh2BJaQREa3/isttnysIKnWx22rcWs+gt7MxRONPRWRnQw1o90FEAtMfWuKFJdF6EAfRG+TtZSKPFlHollwPPkiwyUppPlcuiK0CLsK9cqQ4Jd6CuXwgoqd/aL8raml3/TfG/n6X2S7QVfizODLto2gOpwSt7igWUObhJyLz+Cagi7prHXfOAerVcL7d0AMs4mEaTLO8kOaVjA7mI67KobvFFXTqQ7aOZ9uVRX0DdFwZDaF/atK05i3HsO0MIqHGWzWFMl35nCAF1o0vv6JpH/OUZYOpGF6YZ6pr3HxlC6Au58XN9Id2/hOpz/x/q/w==
