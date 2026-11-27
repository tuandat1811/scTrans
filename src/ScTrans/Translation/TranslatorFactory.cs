using ScTrans.Core;

namespace ScTrans.Translation;

public static class TranslatorFactory
{
    public static ITranslator Create(string mode)
    {
        ITranslator inner = mode switch
        {
            TranslatorModes.GoogleOnly => new GoogleFreeTranslator(),
            TranslatorModes.MyMemoryOnly => new MyMemoryTranslator(),
            _ => new FallbackTranslator([new GoogleFreeTranslator(), new MyMemoryTranslator()]),
        };
        return new CachingTranslator(inner);
    }
}
