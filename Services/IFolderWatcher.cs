namespace AutoPhotoEditor.Services
{
    /// <summary>
    /// Watches a folder for newly created files. Wiring is done via the constructor;
    /// the interface exists so consumers can depend on an abstraction and dispose it.
    /// </summary>
    public interface IFolderWatcher : IDisposable
    {
    }
}
