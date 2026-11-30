namespace LensTool.Translation.Offline;

/// <summary>A file of a model: path in the Hugging Face repo, size and SHA-256 for verification.</summary>
public sealed record ModelFile(string RepoPath, long Size, string Sha256)
{
    public string FileName => RepoPath.Split('/')[^1];
}

/// <summary>
/// A Marian translation model (Opus-MT by Helsinki-NLP, CC-BY 4.0) in ONNX form, pinned to a repo revision.
/// The int8-quantized encoder/decoder are used where the repo has them: ~4x smaller with near-identical quality.
/// </summary>
public sealed record OpusModel(string Source, string Target, string Repo, string Revision, IReadOnlyList<ModelFile> Files)
{
    public string Id => $"opus-mt-{Source}-{Target}";

    public long TotalSize => Files.Sum(f => f.Size);

    public Uri DownloadUri(ModelFile file) => new($"https://huggingface.co/{Repo}/resolve/{Revision}/{file.RepoPath}");

    /// <summary>Encoder ONNX file name (int8 "…_quantized" where the repo has it).</summary>
    public string EncoderFile => Files.First(f => f.FileName.StartsWith("encoder_model", StringComparison.Ordinal)).FileName;

    public string DecoderFile => Files.First(f => f.FileName.StartsWith("decoder_model", StringComparison.Ordinal)).FileName;

    // Spanish, French, German, Ukrainian and Japanese go through English (e.g. ES → EN → RU).
    // English → Japanese is FuguMT (staka, CC BY-SA 4.0): Opus-MT has only a Bible-trained en-jap model.
    // FuguMT has no int8 export, so it is full precision (~360 MB).

    public static OpusModel EnglishToRussian { get; } = new("en", "ru", "Xenova/opus-mt-en-ru", "e050376e960175e8ddc5cff85025dc8436cddd68",
    [
        new("config.json", 1376, "db16bf0ea7bac239273214c3b9ab44577884227371a9a25e0191b7baf8d6f167"),
        new("source.spm", 802781, "16bebef1389a0b8ab452772c4e35b9e605e5713f8ac7baa71ca701394eaa086d"),
        new("target.spm", 1080169, "745998e51ba5b058e38b7ac7765c25c43ed5c1c39cc92b27163b9b2e323c9d7c"),
        new("vocab.json", 2726796, "5cf0d95d930d8d3e783c9e2f46a72f08b43a18060dab4ddefbcb66a733efedcb"),
        new("onnx/encoder_model_quantized.onnx", 51628446, "97f28d8295d231b7da721ded06fa8c034787df2122cd8f85b904abdc4d15bd53"),
        new("onnx/decoder_model_quantized.onnx", 58560874, "7e4e602c31130176b086cd4bf31d6d08d44a6a367617e910870e0ea3e5408574"),
    ]);

    public static OpusModel RussianToEnglish { get; } = new("ru", "en", "Xenova/opus-mt-ru-en", "afe8c6c738ec81b6d033fd8f44f9678a639a7c67",
    [
        new("config.json", 1376, "60dc7d0906dbe42a1d740cdd7e84ce1534685b81fbe16005a0301adac69086ce"),
        new("source.spm", 1080169, "745998e51ba5b058e38b7ac7765c25c43ed5c1c39cc92b27163b9b2e323c9d7c"),
        new("target.spm", 802781, "16bebef1389a0b8ab452772c4e35b9e605e5713f8ac7baa71ca701394eaa086d"),
        new("vocab.json", 2726796, "5cf0d95d930d8d3e783c9e2f46a72f08b43a18060dab4ddefbcb66a733efedcb"),
        new("onnx/encoder_model_quantized.onnx", 51628446, "c10df0466540534bb70c4402d539c349b8bfa9968184cad89f51408cf13e7eb7"),
        new("onnx/decoder_model_quantized.onnx", 58560874, "d880abf58612013815554ef55c98d0f28b68190b2cb6f65c39d6e834f51dda8c"),
    ]);

    public static OpusModel EsToEn { get; } = new("es", "en", "Xenova/opus-mt-es-en", "eadfd7c658a9d8929ac3b8e996b68a68e2c7d480",
    [
        new("config.json", 1433, "fab3a7f93185bc5aa7b419f6a1e6e74d98c8f2a506c94493d3019bf46da3478d"),
        new("source.spm", 825924, "e236ee6d866b635c0142114f8647f39831f9d92534aa2aad75c942f6a78ad0e3"),
        new("target.spm", 801636, "4dd547c24816a335e7b0b2e63376a8f1b3cbfc671eda5ab808dd44fdadaa8791"),
        new("vocab.json", 1720044, "b074b4cca0036ade5a39ea97faabd534e1015482c480fc2cb02c6481983eb163"),
        new("onnx/encoder_model_quantized.onnx", 52899742, "c01e70f8455efc350831aa2af7ed187b16829241f0018ba07d1ba643a391bc18"),
        new("onnx/decoder_model_quantized.onnx", 59842102, "d518f1f0041b2831f0aeb5a087cf899742cd9d4b574f6b98ad9f816b8c06925b"),
    ]);

    public static OpusModel EnToEs { get; } = new("en", "es", "Xenova/opus-mt-en-es", "4b002a4c7edd54a7ced58877258b87f7efd3f892",
    [
        new("config.json", 1468, "499eae1f97eeba63172fc884f92fd727ae803b7ceb79c0f653aa4b011152af2f"),
        new("source.spm", 801636, "4dd547c24816a335e7b0b2e63376a8f1b3cbfc671eda5ab808dd44fdadaa8791"),
        new("target.spm", 825924, "e236ee6d866b635c0142114f8647f39831f9d92534aa2aad75c942f6a78ad0e3"),
        new("vocab.json", 1720044, "b074b4cca0036ade5a39ea97faabd534e1015482c480fc2cb02c6481983eb163"),
        new("onnx/encoder_model_quantized.onnx", 52899742, "03434edd1147e6c49e22066e9dc5888235e99cc35a6711d1c4ea5b06455d5da9"),
        new("onnx/decoder_model_quantized.onnx", 59842102, "2b45074cc819f1d901e40510d7bc0781d99327d16c7eca04518c4ee0c3d6ba10"),
    ]);

    public static OpusModel FrToEn { get; } = new("fr", "en", "Xenova/opus-mt-fr-en", "6b166a182780e118c997879d0ad5be4b53671644",
    [
        new("config.json", 1411, "6c2851f154d7b88c7767e4fdcf8a5694a36a456bfa6cbcde1b13fdbade3b56f6"),
        new("source.spm", 802397, "78d0e717c77053f1c4b856d8661d9cb87c64f083a35418c087b9146300e4f585"),
        new("target.spm", 778395, "173e9f493a668fe396d599e28d414a201193094e6ffd7a4678e5aab0f6d3d838"),
        new("vocab.json", 1458196, "f2ba9c69ae20f96b8bd821239a9152be422394f980350b77907cffc183db5f2d"),
        new("onnx/encoder_model_quantized.onnx", 50090398, "e727cb26ac6bf816394c49671af69c9ae5798868fed1e40849872415dffc1772"),
        new("onnx/decoder_model_quantized.onnx", 57010810, "8c5a0c5d113a1c4c5ae46e014aacf770f3bff2109fe8b74ead6aae5c5f408ffc"),
    ]);

    public static OpusModel EnToFr { get; } = new("en", "fr", "Xenova/opus-mt-en-fr", "28726206f80896b90035bd99cccd5cc1e151f916",
    [
        new("config.json", 1411, "b522b73fcc86f77981349c1df2a2e041eed0dbcbea4acf2635019cf21d51ffc0"),
        new("source.spm", 778395, "173e9f493a668fe396d599e28d414a201193094e6ffd7a4678e5aab0f6d3d838"),
        new("target.spm", 802397, "78d0e717c77053f1c4b856d8661d9cb87c64f083a35418c087b9146300e4f585"),
        new("vocab.json", 1458196, "f2ba9c69ae20f96b8bd821239a9152be422394f980350b77907cffc183db5f2d"),
        new("onnx/encoder_model_quantized.onnx", 50090398, "0a81bdba62f53223740a8c6c6f58e716eba8ea1f92dfa569caf27ed5e3b6a0f7"),
        new("onnx/decoder_model_quantized.onnx", 57010810, "bdacc5f38e4d2b805a2fc9f38cf43844cdea56666e735137dbacf2a54a785257"),
    ]);

    public static OpusModel DeToEn { get; } = new("de", "en", "Xenova/opus-mt-de-en", "399dfd68706739fffd503f876093e455ae268a06",
    [
        new("config.json", 1376, "6754743ec4754957d8552dad869d1314f3af6626b67446ec4cebe5e2fbaa0fc4"),
        new("source.spm", 796845, "bbd1f495eea99c8e21ae086d9146e0fa7b096c3dfdd9ba07ab8b631889df5c9b"),
        new("target.spm", 768489, "678f2a1177d8389f67b66299762dcc4fc567e89b07e212ba91b0c56daecf47ce"),
        new("vocab.json", 1389436, "d5acea957b265a78554999144459c5e391e0df525864edc8287bc090290baa44"),
        new("onnx/encoder_model_quantized.onnx", 49366942, "4cedda8f8c89b72a42b3c6cd1e7a27f2de24457093e3bf80cb3e46829641fcd8"),
        new("onnx/decoder_model_quantized.onnx", 56281702, "e44c1c4b50e8f51e49d4d5e54a9af1550dc74763d4023644a38af62611e6efc9"),
    ]);

    public static OpusModel EnToDe { get; } = new("en", "de", "Xenova/opus-mt-en-de", "1ca130c44c4c5441ef16d48aae521a424ab644f7",
    [
        new("config.json", 1411, "517955ebf66cd6523f9982851dd41771b74fb2d9c00b4933ba2922ac7a63336f"),
        new("source.spm", 768489, "678f2a1177d8389f67b66299762dcc4fc567e89b07e212ba91b0c56daecf47ce"),
        new("target.spm", 796845, "bbd1f495eea99c8e21ae086d9146e0fa7b096c3dfdd9ba07ab8b631889df5c9b"),
        new("vocab.json", 1389436, "d5acea957b265a78554999144459c5e391e0df525864edc8287bc090290baa44"),
        new("onnx/encoder_model_quantized.onnx", 49366942, "15834b45fabd2dfb8c6c029b3ca3e7289aeefd90ece798ce42bcf548d1bd3b8d"),
        new("onnx/decoder_model_quantized.onnx", 56281702, "75ef79aa9bde9e3dce9ca584c29507be5f464973f6c600c89ff419bc8de29ebc"),
    ]);

    public static OpusModel UkToEn { get; } = new("uk", "en", "Xenova/opus-mt-uk-en", "b2ad6afa424aaeff8913ff350860b7a7b7c0a607",
    [
        new("config.json", 1376, "40aceb41a0b2d5822100b08cf6b80f13a246e1104ec4bdf0904d62661b75063a"),
        new("source.spm", 1007605, "7abd810b2df512e6fe177f8732f6a0b3107614c84cc52aba20d805b4cb0d7b6b"),
        new("target.spm", 808645, "4dc9157e60a15b157c2f3d5f892379b03aed111c9fe8ac7cecba5f2aa56379ef"),
        new("vocab.json", 2490886, "e8b45188b1db6a4e0f960813e1bd493948ab0bc4d57b069ea03e77a78b7567d4"),
        new("onnx/encoder_model_quantized.onnx", 51151774, "5e8c4c7e88742efa0a8e013f3897f17e29357d54b8c86a13472669546d6ed561"),
        new("onnx/decoder_model_quantized.onnx", 58080478, "83b44c8e29a1667c010f9ce6a261c060f03d55f25b57715be7e148a090d8674e"),
    ]);

    public static OpusModel EnToUk { get; } = new("en", "uk", "Xenova/opus-mt-en-uk", "e6ca587292984b343fd829b6430ed55858496525",
    [
        new("config.json", 1376, "ebc0566353109870e23f338060577d54803ca5d6eb97f1752d53f7402ab92dfb"),
        new("source.spm", 808645, "4dc9157e60a15b157c2f3d5f892379b03aed111c9fe8ac7cecba5f2aa56379ef"),
        new("target.spm", 1007605, "7abd810b2df512e6fe177f8732f6a0b3107614c84cc52aba20d805b4cb0d7b6b"),
        new("vocab.json", 2490886, "e8b45188b1db6a4e0f960813e1bd493948ab0bc4d57b069ea03e77a78b7567d4"),
        new("onnx/encoder_model_quantized.onnx", 51151774, "234c3738c258b3b7c913452a4ab6203b1a24f459355af8ef563dd4d94792d087"),
        new("onnx/decoder_model_quantized.onnx", 58080478, "60881867e00ee1c5ef5fb79cde3a52e5d76437199731cd6896b1cd948bb3ea29"),
    ]);

    public static OpusModel JaToEn { get; } = new("ja", "en", "Xenova/opus-mt-ja-en", "1a906cfaaf7c8f4193f67f5885c082aa6dbd9d16",
    [
        new("config.json", 1376, "d35476f1d3858883feec67e5a63ddc387452a70fda9c8e26db99c71aa2ad6a34"),
        new("source.spm", 781853, "d0b5c3b10b5959f056ff2c86e2f2356129242ff1fc72d3a4a34d6a8c0eee4e57"),
        new("target.spm", 801883, "35d89c704e270d441fade716a3931d49c43179400682edcca7f180694982a2f6"),
        new("vocab.json", 1622775, "a1667b43d021e09c76f385101bd473f20b5691a12cdca7dda43e4a8daff20021"),
        new("onnx/encoder_model_quantized.onnx", 50705822, "345262b16bcdda1468b0f3380c112b7ce79f731176b4b1d21f6edd5b2ae0d25c"),
        new("onnx/decoder_model_quantized.onnx", 57631042, "ec639efdbb8dd9a5c458ab3aeeaee34402b21200eb9c24a95a32a16f0bb22d66"),
    ]);

    public static OpusModel EnToJa { get; } = new("en", "ja", "tttza/fugumt-en-ja-onnx", "80dffdbdf19ca0177f184143a77532d158593cfa",
    [
        new("config.json", 1018, "c3c070ad5809fcf390b22a1433e0947e07af55f9ae77369953bb7e91004b806f"),
        new("source.spm", 768297, "92fcbf6449e47457866ec98891dab09ef625e57d9637fe3fdbbe44fc1a365b6d"),
        new("target.spm", 768297, "92fcbf6449e47457866ec98891dab09ef625e57d9637fe3fdbbe44fc1a365b6d"),
        new("vocab.json", 823093, "94b0cf8945069eaf28afb0a86db0d47516eac57e7565e9b8e26f38004bf4a1d9"),
        new("encoder_model.onnx", 142318198, "f88417cf03b76d04edf5d3c48fbf64f85037774509b35e389effca01ef6d556b"),
        new("decoder_model.onnx", 233350760, "d5f4832ae70afff667dd72728cb7605bde9143e76e514bdffcc015940014985c"),
    ]);

    public static IReadOnlyList<OpusModel> All { get; } =
    [
        EnglishToRussian, RussianToEnglish, EsToEn, EnToEs, FrToEn, EnToFr, DeToEn, EnToDe, UkToEn, EnToUk, JaToEn, EnToJa,
    ];
}
