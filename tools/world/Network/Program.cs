if(args.Length!=3)throw new ArgumentException("Usage: Network input.osm.pbf game/data/world.json output-directory");
if(!BitConverter.IsLittleEndian)throw new PlatformNotSupportedException("Requires a little endian system");
using var map=new Map(args[1],args[2]);
Pbf.Load(args[0],map);
map.Save(args[2]);
Audit.Run(args[2]);
