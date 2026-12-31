using System.Collections.Immutable;
using NotesShared;

namespace NotesSample;

/// <summary>The app's data, which any component can use, and the requests for it.</summary>
internal static class Data
{
    /// <summary>The server. Program.cs sets it, and so do tests.</summary>
    public static HttpClient Http { get; set; } = new();

    public static readonly Query<ImmutableList<Note>> Notes = new(async cancel =>
        await Http.GetFromJsonAsync("api/notes", NotesJson.Default.ImmutableListNote, cancel) ?? []);

    /// <summary>Shows the note at once, and takes it back if the server refuses it.</summary>
    /// <exception cref="HttpRequestException">It couldn't be saved.</exception>
    public static Task AddNoteAsync(Note note) => Notes.UpdateAsync(notes => notes.Add(note), async () =>
    {
        using var response = await Http.PostAsJsonAsync("api/notes", note, NotesJson.Default.Note);
        response.EnsureSuccessStatusCode();
    });
}
