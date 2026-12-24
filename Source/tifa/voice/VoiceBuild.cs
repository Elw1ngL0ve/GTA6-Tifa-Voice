internal static class VoiceBuild {
    public static string Hash(string key){
        if (key=="v090")return "C3E74A02E4A51BD9834DAF0E76071EA65B2EC475135E020F74B39D9C1DA6606B";
        if (key=="v081")return "E836B3BD433C22797145890FBC7BEA0CA7F62632E7A29F6AB6906BC39E004A32";
        throw new System.ArgumentException(key);
    }
}
