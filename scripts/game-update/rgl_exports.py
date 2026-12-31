import pefile, struct
def exports(path):
    pe = pefile.PE(path, fast_load=True)
    d = pe.OPTIONAL_HEADER.DATA_DIRECTORY[0]
    img = pe.get_memory_mapped_image()
    (_, _, _, _, _, base, nfunc, nname, afunc, aname, aord) = struct.unpack_from("<IIHHIIIIIII", img, d.VirtualAddress)
    out = {}
    for i in range(nname):
        nrva = struct.unpack_from("<I", img, aname + 4 * i)[0]
        o = struct.unpack_from("<H", img, aord + 2 * i)[0]
        f = struct.unpack_from("<I", img, afunc + 4 * o)[0]
        e = img.index(b"\0", nrva)
        out[img[nrva:e].decode()] = f
    return pe, img, out
