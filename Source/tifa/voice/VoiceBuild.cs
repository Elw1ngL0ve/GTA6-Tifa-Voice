internal static class VoiceBuild {
    public static string Hash(string key){
        if (key=="v090")return "DC317379B9A584EF018C737F262B4A56F32CC2D2D972993095EB9BBDB3D05987";
        if (key=="v081")return "E836B3BD433C22797145890FBC7BEA0CA7F62632E7A29F6AB6906BC39E004A32";
        throw new System.ArgumentException(key);
    }
}
