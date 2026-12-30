namespace LowAgeCommon.Copying;

/// <summary>An object that knows a better way to copy itself than field by field (e.g. sharing what never changes).</summary>
public interface ICopiesItself
{
    /// <returns>A copy that changes on its own; what it refers to is copied with <see cref="ObjectCopier.CopyOf{T}"/>.
    /// </returns>
    object CopyItself(ObjectCopier copier);
}
