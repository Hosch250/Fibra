using NotesSample;

Data.Http = new() { BaseAddress = new(Window.Location.Origin) };
Fibra.Dom.CreateRoot("#app").Render(NotesApp.Create());
