using System.Buffers.Binary;
using System.Numerics;

namespace ScOWL.Databases.Firebird;

/// <summary>
/// ChaCha20, which .NET offers only together with a check that Firebird does not use. Encrypting and decrypting are the same.
/// </summary>
internal sealed class ChaChaCipher
{
    private const int BlockLength = 64;
    private const int CounterPlace = 12;
    private const int LongNonce = 16;

    private readonly uint[] _state = new uint[BlockLength / sizeof(uint)];
    private readonly byte[] _mask = new byte[BlockLength];
    private readonly bool _hasLongCounter;
    private int _used = BlockLength;
    private bool _isFull;

    /// <summary>Starts with a key of 32 bytes.</summary>
    /// <param name="key">The key.</param>
    /// <param name="nonce">8 bytes, or 12 bytes and the 4 of the first count.</param>
    internal ChaChaCipher(ReadOnlySpan<byte> key, ReadOnlySpan<byte> nonce)
    {
        ReadOnlySpan<byte> start = "expand 32-byte k"u8;
        _hasLongCounter = nonce.Length < LongNonce;
        ReadWords(start, 0);
        ReadWords(key, start.Length / sizeof(uint));
        if (_hasLongCounter)
        {
            ReadWords(nonce, CounterPlace + 2);
            return;
        }

        ReadWords(nonce[..^sizeof(uint)], CounterPlace + 1);
        _state[CounterPlace] = BinaryPrimitives.ReadUInt32BigEndian(nonce[^sizeof(uint)..]);
    }

    /// <summary>Encrypts or decrypts the next bytes, in their place.</summary>
    internal void Apply(Span<byte> bytes)
    {
        for (int index = 0; index < bytes.Length; index++)
        {
            if (_used == BlockLength)
            {
                MakeMask();
            }

            bytes[index] ^= _mask[_used++];
        }
    }

    private void ReadWords(ReadOnlySpan<byte> bytes, int place)
    {
        for (int index = 0; index < bytes.Length; index += sizeof(uint))
        {
            _state[place++] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[index..]);
        }
    }

    private void MakeMask()
    {
        // The same mask twice would give away what was sent.
        if (_isFull)
        {
            throw new InvalidOperationException("This connection has sent too much to stay secret.");
        }

        const int DoubleRounds = 10;
        Span<uint> words = stackalloc uint[_state.Length];
        _state.CopyTo(words);
        for (int round = 0; round < DoubleRounds; round++)
        {
            Mix(words, 0, 4, 8, 12);
            Mix(words, 1, 5, 9, 13);
            Mix(words, 2, 6, 10, 14);
            Mix(words, 3, 7, 11, 15);
            Mix(words, 0, 5, 10, 15);
            Mix(words, 1, 6, 11, 12);
            Mix(words, 2, 7, 8, 13);
            Mix(words, 3, 4, 9, 14);
        }

        for (int index = 0; index < words.Length; index++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(_mask.AsSpan(index * sizeof(uint)), words[index] + _state[index]);
        }

        _used = 0;
        _isFull = ++_state[CounterPlace] == 0 && (!_hasLongCounter || ++_state[CounterPlace + 1] == 0);
    }

    private static void Mix(Span<uint> words, int a, int b, int c, int d)
    {
        words[a] += words[b];
        words[d] = BitOperations.RotateLeft(words[d] ^ words[a], 16);
        words[c] += words[d];
        words[b] = BitOperations.RotateLeft(words[b] ^ words[c], 12);
        words[a] += words[b];
        words[d] = BitOperations.RotateLeft(words[d] ^ words[a], 8);
        words[c] += words[d];
        words[b] = BitOperations.RotateLeft(words[b] ^ words[c], 7);
    }
}
