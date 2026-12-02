/* Linux PTY helper for RtlTerminal; GPL-3.0. */
#define _GNU_SOURCE
#include <pty.h>
#include <poll.h>
#include <sys/ioctl.h>
#include <sys/wait.h>
#include <signal.h>
#include <unistd.h>
#include <errno.h>
#include <stdlib.h>
#include <stdio.h>
#include <string.h>
#include <fcntl.h>
static volatile sig_atomic_t stop;
static void stopped(int sig) { (void)sig; stop=1; }
static int write_all(int fd,const void *data,size_t len) {
 const char *p=data;
 while(len) { ssize_t n=write(fd,p,len); if(n<0 && errno==EINTR) continue; if(n<=0) return -1; p+=n;len-=(size_t)n; } return 0;
}
int main(int argc,char **argv) {
 if(argc<4) return 2;
 char *end; long cols=strtol(argv[1],&end,10); if(*end||cols<1||cols>65535) return 2;
 long rows=strtol(argv[2],&end,10); if(*end||rows<1||rows>65535) return 2;
 struct winsize ws={.ws_row=(unsigned short)rows,.ws_col=(unsigned short)cols};
 int master; pid_t child=forkpty(&master,NULL,NULL,&ws);
 if(child<0){perror("forkpty");return 1;}
 if(child==0){setenv("TERM","xterm-256color",1);execvp(argv[3],argv+3);perror("execvp");_exit(127);}
 struct sigaction sa={.sa_handler=stopped};sigemptyset(&sa.sa_mask);
 sigaction(SIGTERM,&sa,NULL);sigaction(SIGINT,&sa,NULL);signal(SIGPIPE,SIG_IGN);
 /* stdin protocol: I + uint16 big-endian length + bytes; R + cols/rows uint16; Q. */
 unsigned char frame[65538];size_t used=0;int status=0,reaped=0;
 while(!stop){
  struct pollfd fds[2]={{master,POLLIN,0},{STDIN_FILENO,POLLIN,0}};
  int n=poll(fds,2,100);if(n<0){if(errno==EINTR)continue;break;}
  if(fds[0].revents&(POLLIN|POLLHUP|POLLERR)){
   char buf[8192];ssize_t k=read(master,buf,sizeof buf);
   if(k<=0||write_all(STDOUT_FILENO,buf,(size_t)k)<0)break;
  }
  if(fds[1].revents&POLLIN){
   ssize_t k=read(STDIN_FILENO,frame+used,sizeof frame-used);if(k<=0)break;used+=(size_t)k;
   size_t pos=0;
   while(pos<used){
    unsigned char op=frame[pos];size_t avail=used-pos;
    if(op=='Q'){stop=1;break;}
    if(op=='R'){if(avail<5)break;ws.ws_col=(frame[pos+1]<<8)|frame[pos+2];ws.ws_row=(frame[pos+3]<<8)|frame[pos+4];if(ws.ws_col&&ws.ws_row)ioctl(master,TIOCSWINSZ,&ws);pos+=5;}
    else if(op=='I'){if(avail<3)break;size_t len=(frame[pos+1]<<8)|frame[pos+2];if(avail<3+len)break;if(write_all(master,frame+pos+3,len)<0){stop=1;break;}pos+=3+len;}
    else {stop=1;break;}
   }
   memmove(frame,frame+pos,used-pos);used-=pos;
  }
  if(fds[1].revents&(POLLHUP|POLLERR))break;
  if(waitpid(child,&status,WNOHANG)==child){reaped=1; /* drain remaining PTY output */ 
   for(;;){struct pollfd p={master,POLLIN,0};if(poll(&p,1,0)<=0||!(p.revents&POLLIN))break;char b[8192];ssize_t k=read(master,b,sizeof b);if(k<=0||write_all(STDOUT_FILENO,b,(size_t)k)<0)break;}break;}
 }
 close(master);
 if(!reaped){kill(-child,SIGHUP);kill(child,SIGHUP);for(int i=0;i<20;i++){if(waitpid(child,&status,WNOHANG)==child){reaped=1;break;}usleep(10000);}if(!reaped){kill(-child,SIGKILL);kill(child,SIGKILL);while(waitpid(child,&status,0)<0&&errno==EINTR){}}}
 return WIFEXITED(status)?WEXITSTATUS(status):WIFSIGNALED(status)?128+WTERMSIG(status):1;
}
