for (int i = 0; i < 12; i++)
{
    var petal = new Circle(0.9, Hsv(i * 30)).SetFill(opacity: 0.25).MoveTo(Vec2.Polar(2, (i * 30) * Degrees));
    Play(GrowFromCenter(petal).Duration(0.3));
}

var text = new Text("12 petals, 1 loop", 30);
Play(Write(text));
Wait();
FadeOutAll();

// ---- Visual graph for Kinema Studio. Delete these two lines to keep only the code. ----
// kinema-graph cd62e114b4a5 jZTNbsMgEIRfxdpjRSsb/yThKXqveqAxbmkJRJikSSO/ewV2wlLZVW6OmG9mvUx8gaOwvTQaWEFAm1b0wF4uIFtgoAsg4M57AQx6x60DAkeuDl5zGQZyldEos2IvuNedgNF1jvTg5M4/QEEBsWVkO2N3B8VH+JEWDYEzMFrV2KUDBjx7yMocu1TR5eMgRofVHI+YOjJ7o7hNqLLe4FQLDJKxmwhvpd2qKbMs1zFU810wF44rvDno5Y8/yJ82QKCTSoUftMYBqxjwbs33aN/kebBf1X8XGxxKbLCOBk6cpitpKJoPOXiBv5ksDNuTrMiUMXsg11nTdW+i97eVbnr5DcX3jeRFjvRcTrMUNF/So951vBVcqQmpkkoNwysBJfXX2NnOmt21tf75WWr/8h9Ceztza6oZD6QGH3mlaEJJ3YrTDSsRxhOqTChzcDemQozv5H1UjZP0u0q5apFrELc1ytiEq+/iuPtnIW+mPd+o1fIam8UoDJm3z3+yHL6y0LX5LF/x+SwM/c0Kf7r5rLGo82HhbIkLhUXcK5k+mOy+T+nwCw==
