"""The meshopt decoder that lets Blender read the Mesh2Motion clips (#358)."""
import base64
import json
import math
import runpy
import struct
import unittest
from pathlib import Path

M=runpy.run_path(str(Path(__file__).with_name("glb_meshopt.py")))
# Forty vertices of eight bytes and their version 0 encoding by meshoptimizer 0.22: columns that
# need no bits, two, four and eight, with values that overflow into the following bytes.
PLAIN=base64.b85decode("0079yrTPE>0SCy*O$7h}0uIQ^$^`%f0~N@~7zF?c1RTi8B?SNw1tZAHFa-b^1}ezNy9EFw2QkRW9R&a}2sp^fZ3O^82|vil69oWK3P#AuECm2$3r)z%-ueJ}3{=R-)&&5N4O_^`BLx7d4r0j4dj$Z*4{6BAE(HML5OB!J*#!Uq5qHSS9t8j)5`M_YKLr3p6NSjhas>cs6pYBq9|ZuA6_d!w%LM?r7MjS(8TtU^7oo_?aRmSo7^uj|7X<)78L!C6L<InG8n(#Flm!5!8@<TL)&&6B9K^`UNd*899m~kdJOuzr9@5Cjodp1dAKA#sTm=BZAmGT#Gz9<vA?L`*VEO<-BJRk^z6Ah;BlXD2F$Dn0B>c$8AO!#rB?HLG9t8kdCJM;PX$1hJClScV{sjQ>")
PACKED=base64.b85decode("pcN{rs;a80s;a80001fu?(XjH?(XjH?(XjH?(XjH?(XgY000008UiCCG9w}~BO)>*A~GW)GP>&k00RR99{{iVoEjGC#Gtb>n-7|>nW>6GW~HZ`u(MjAgytE-f&c#i08d!F<{<-?)fF%R1Hcv)761<b02LNI0000L762ar0tN~W5*8XBA|@&>GB!FsLPknXQdU}CVrFV?a&~(E{{R4ff`*EYl9rkP0000000000000000000000000000000LaLt`Tzg")


def compressed(views,packed):
    """A binary glTF whose buffer views are all compressed."""
    document={"asset":{"version":"2.0"},"extensionsUsed":["EXT_meshopt_compression"],
              "extensionsRequired":["EXT_meshopt_compression"],"buffers":[{"byteLength":len(packed)}],"bufferViews":views}
    text=json.dumps(document).encode()
    text+=b" "*(-len(text)%4)
    packed+=b"\0"*(-len(packed)%4)
    return b"".join((struct.pack("<4sII",b"glTF",2,28+len(text)+len(packed)),struct.pack("<I4s",len(text),b"JSON"),text,
                     struct.pack("<I4s",len(packed),b"BIN\0"),packed))


class MeshoptTests(unittest.TestCase):
    def test_vertices_decode_as_the_reference_encoder_wrote_them(self):
        self.assertEqual(M["vertices"](PACKED,40,8),PLAIN)

    def test_a_truncated_or_newer_stream_is_refused(self):
        with self.assertRaises(ValueError):M["vertices"](b"\xa1"+PACKED[1:],40,8)
        # Far fewer vertices than the stream holds leave bytes unread.
        with self.assertRaises(ValueError):M["vertices"](PACKED,16,8)

    def test_filters_rebuild_floats_and_rotations(self):
        words=struct.pack("<2i",(-2<<24)|(6&0xffffff),(3<<24)|(-5&0xffffff))
        self.assertEqual(struct.unpack("<2f",M["exponential"](words)),(1.5,-40.))
        # x=.5 of a unit quaternion whose largest component, w, was left out: stored last.
        scale=32767
        stored=struct.pack("<4h",round(.5*math.sqrt(2)*scale),0,0,scale|0)
        x,y,z,w=(v/32767 for v in struct.unpack("<4h",M["quaternions"](stored)))
        self.assertAlmostEqual(w,math.sqrt(1-x*x),3)
        self.assertAlmostEqual(x*x+y*y+z*z+w*w,1.,3)
        self.assertEqual((y,z),(0.,0.))

    def test_a_compressed_file_becomes_a_plain_one(self):
        view={"buffer":1,"byteOffset":0,"byteLength":len(PLAIN),"byteStride":8,"extensions":{"EXT_meshopt_compression":
              {"buffer":0,"byteOffset":0,"byteLength":len(PACKED),"byteStride":8,"count":40,"mode":"ATTRIBUTES"}}}
        plain=M["unpack"](compressed([view],PACKED))
        size=struct.unpack_from("<I",plain,12)[0]
        document=json.loads(plain[20:20+size])
        self.assertNotIn("extensionsRequired",document)
        self.assertNotIn("extensions",document["bufferViews"][0])
        self.assertEqual(document["buffers"],[{"byteLength":len(PLAIN)}])
        self.assertEqual(plain[28+size:28+size+len(PLAIN)],PLAIN)
        self.assertEqual(struct.unpack_from("<I",plain,8)[0],len(plain))


if __name__=="__main__":unittest.main()
