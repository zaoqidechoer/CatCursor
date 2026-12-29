#include <windows.h>
#include <compressapi.h>
#include <fstream>
#include <vector>
#include <cstdio>
#include <cstring>

// Match Windows' built-in decompressor. No runtime installation or disk cache.
int main(int argc,char** argv){
    if(argc!=3&&argc!=4)return 1;
    const char* magic=(argc==4&&std::strlen(argv[3])==4)?argv[3]:"CAT4";
    std::ifstream in(argv[1],std::ios::binary|std::ios::ate);
    auto length=in.tellg();
    if(length<12||length>128*1024*1024)return 2;
    unsigned n=static_cast<unsigned>(length);
    std::vector<unsigned char> source(n);
    in.seekg(0);
    if(!in.read(reinterpret_cast<char*>(source.data()),n))return 3;
    COMPRESSOR_HANDLE pack=nullptr;
    if(!CreateCompressor(COMPRESS_ALGORITHM_XPRESS_HUFF,nullptr,&pack))return 4;
    SIZE_T bytes=0;
    Compress(pack,source.data(),n,nullptr,0,&bytes);
    if(!bytes)return 5;
    std::vector<unsigned char> output(bytes);
    BOOL ok=Compress(pack,source.data(),n,output.data(),bytes,&bytes);
    CloseCompressor(pack);
    if(!ok)return 6;
    std::ofstream out(argv[2],std::ios::binary);
    out.write(magic,4);
    out.write(reinterpret_cast<char*>(&n),4);
    out.write(reinterpret_cast<char*>(output.data()),bytes);
    out.close();
    printf("Cat paths: %u to %zu bytes\n",n,bytes);
    return out?0:7;
}
