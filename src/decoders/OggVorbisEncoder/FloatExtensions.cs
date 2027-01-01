namespace OggVorbisEncoder
{

public static class FloatExtensions
{
    public static unsafe float ToDecibel(this float x)
    {
        uint i = *(uint*)&x;
        i &= 0x7fffffff;
        return i * 7.17711438e-7f - 764.6161886f;
    }
}

}
