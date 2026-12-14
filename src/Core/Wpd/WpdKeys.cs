using System;
using Api = GarminMusicManager.Core.Wpd.Interop.Api;

namespace GarminMusicManager.Core.Wpd
{
    internal static class WpdKeys
    {
        public static readonly Api._tagpropertykey ObjectId = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 2);
        public static readonly Api._tagpropertykey ObjectParentId = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 3);
        public static readonly Api._tagpropertykey ObjectName = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 4);
        public static readonly Api._tagpropertykey ObjectFormat = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 6);
        public static readonly Api._tagpropertykey ObjectContentType = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 7);
        public static readonly Api._tagpropertykey ObjectSize = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 11);
        public static readonly Api._tagpropertykey ObjectOriginalFileName = Key("ef6b490d-5cd8-437a-affc-da8b60ee4a3c", 12);
        public static readonly Api._tagpropertykey FunctionalObjectCategory = Key("8f052d93-abca-4fc5-a5ac-b01df4dbe598", 2);
        public static readonly Api._tagpropertykey MediaTitle = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 18);
        public static readonly Api._tagpropertykey MediaDuration = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 19);
        public static readonly Api._tagpropertykey MediaArtist = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 24);
        public static readonly Api._tagpropertykey MediaAlbum = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 25);
        public static readonly Api._tagpropertykey MediaGenre = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 32);
        public static readonly Api._tagpropertykey MediaTrackNumber = Key("2ed8ba05-0ad3-42dc-b0d0-bc95ac396ac8", 22);
        public static readonly Api._tagpropertykey StorageCapacity = Key("01a3057a-74d6-4e80-bea7-dc4c212ce50a", 4);
        public static readonly Api._tagpropertykey StorageFreeSpace = Key("01a3057a-74d6-4e80-bea7-dc4c212ce50a", 5);
        public static readonly Api._tagpropertykey ResourceDefault = Key("e81e79be-34f0-41bf-b53f-f1a06ae87842", 0);

        private static Api._tagpropertykey Key(string guid, uint pid)
        {
            Api._tagpropertykey key = new Api._tagpropertykey();
            key.fmtid = new Guid(guid);
            key.pid = pid;
            return key;
        }
    }

    internal static class WpdGuids
    {
        public static readonly Guid FunctionalObject = new Guid("99ed0160-17ff-4c44-9d98-1d7a6f941921");
        public static readonly Guid Folder = new Guid("27e2e392-a111-48e0-ab0c-e17705a05f85");
        public static readonly Guid FunctionalCategoryStorage = new Guid("23f05bbc-15de-4c2a-a55b-a9af5ce412ef");
    }
}
