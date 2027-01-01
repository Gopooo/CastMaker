// What this program needs of System.Memory, which .NET Framework does not have.
namespace System
{
    public struct Span<T>
    {
        readonly T[] all; readonly int from; public readonly int Length;
        public Span(T[] a, int start, int length) { all = a; from = start; Length = length; }
        public T this[int i] { get { return all[from + i]; } set { all[from + i] = value; } }
        public static implicit operator Span<T>(T[] a) { return a == null ? new Span<T>() : new Span<T>(a, 0, a.Length); }
        public Span<T> Slice(int start) { return new Span<T>(all, from + start, Length - start); }
        public Span<T> Slice(int start, int length) { return new Span<T>(all, from + start, length); }
        public void Clear() { Array.Clear(all, from, Length); }
        public void Fill(T v) { for (int i = 0; i < Length; i++) all[from + i] = v; }
        public void CopyTo(Span<T> to) { Array.Copy(all, from, to.all, to.from, Length); }
    }
    public struct Memory<T>
    {
        readonly T[] all; readonly int from; public readonly int Length;
        public Memory(T[] a, int start, int length) { all = a; from = start; Length = length; }
        public Span<T> Span { get { return new Span<T>(all, from, Length); } }
        public static implicit operator Memory<T>(T[] a) { return new Memory<T>(a, 0, a.Length); }
        public Memory<T> Slice(int start) { return new Memory<T>(all, from + start, Length - start); }
        public Memory<T> Slice(int start, int length) { return new Memory<T>(all, from + start, length); }
    }
    public static class Spans { public static Memory<T> AsMemory<T>(this T[] a, int start, int length) { return new Memory<T>(a, start, length); } public static Memory<T> AsMemory<T>(this T[] a, int start) { return new Memory<T>(a, start, a.Length - start); } public static Span<T> AsSpan<T>(this T[] a, int start) { return new Span<T>(a, start, a.Length - start); } public static Span<T> AsSpan<T>(this T[] a, int start, int length) { return new Span<T>(a, start, length); } public static Span<T> AsSpan<T>(this T[] a) { return a; } }
}
namespace System.Buffers
{
    internal class ArrayPool<T> { public static readonly ArrayPool<T> Shared = new ArrayPool<T>(); public T[] Rent(int n) { return new T[n]; } public void Return(T[] a) { } }
}
